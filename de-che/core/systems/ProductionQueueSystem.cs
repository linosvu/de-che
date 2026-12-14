using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Hàng đào tạo của nhà đã hoàn thành. Trừ tài nguyên lúc xếp; mục mới bắt đầu từ tick sau.
public static class ProductionQueueSystem
{
    public const int MaxQueue = 10;
    public const int ExitWaitTicks = 10;
    public const float ExitSearchRadius = 6f;

    public static void Advance(WorldSimulation world, List<AlertEvent> alerts, ISet<int> changedBuildings)
    {
        // One authoritative population snapshot per owner, updated immediately
        // after each birth so simultaneous completions cannot spend one slot twice.
        var populations = new Dictionary<int,(int Current,int Cap)>();
        foreach (var original in world.Buildings.Values.ToList())
        {
            var building = original;
            if (building.Status != BuildingStatus.Complete || building.ConstructionQueue.Count == 0)
                continue;
            if (!world.Data.TryGetUnit(building.ConstructionQueue[0].EntityType, out var def))
                continue;

            if (!populations.TryGetValue(building.PlayerId,out var population))
            {
                population = (PopulationSystem.ComputeCurrentPop(world.Units.Values,building.PlayerId),
                    PopulationSystem.ComputePopCap(world.Buildings.Values,world.Data,building.PlayerId));
                populations[building.PlayerId] = population;
            }
            bool blocked = population.Current >= population.Cap;
            if (building.ProductionPopulationBlocked != blocked)
            {
                building = building with { ProductionPopulationBlocked = blocked };
                world.Buildings[building.BuildingId] = building;
                changedBuildings.Add(building.BuildingId);
            }
            // Keep paid items and training progress intact. Population waiting
            // is separate from a blocked exit and must not poll for an exit.
            if (blocked) continue;

            var queue = building.ConstructionQueue.ToList();
            var front = queue[0];
            if (front.TimeRemaining > 0f && !building.ProductionHalted)
            {
                float remain = front.TimeRemaining - WorldSimulation.TickSeconds;
                queue[0] = front with { TimeRemaining = remain };
                float progress = def.TrainTime <= 0f ? 1f : 1f - MathF.Max(0f, remain) / def.TrainTime;
                if (remain > 0f)
                {
                    world.Buildings[building.BuildingId] = building with { ConstructionQueue = queue, ProductionProgress = progress };
                    changedBuildings.Add(building.BuildingId);
                    continue;
                }
                front = queue[0];
            }

            float radius = def.CollisionRadius > 0f ? def.CollisionRadius : 0.4f;
            var exit = ExitPoint(building);
            if (Clear(world, exit, radius))
            {
                Spawn(world, building, queue, def.UnitType, exit, changedBuildings, alerts);
                populations[building.PlayerId] = (population.Current+1,population.Cap);
                continue;
            }

            int waited = building.ExitBlockedTicks + 1;
            if (!building.ProductionHalted && waited < ExitWaitTicks)
            {
                world.Buildings[building.BuildingId] = building with { ConstructionQueue = queue, ExitBlockedTicks = waited, ProductionProgress = 1f };
                changedBuildings.Add(building.BuildingId);
                continue;
            }

            if (TryFindExit(world, exit, radius, out var spot))
            {
                Spawn(world, building, queue, def.UnitType, spot, changedBuildings, alerts);
                populations[building.PlayerId] = (population.Current+1,population.Cap);
                continue;
            }

            world.Buildings[building.BuildingId] = building with
            {
                ConstructionQueue = queue, ExitBlockedTicks = ExitWaitTicks, ProductionHalted = true, ProductionProgress = 1f,
            };
            changedBuildings.Add(building.BuildingId);
            alerts.Add(new AlertEvent { Type = AlertEventType.BuildingExitBlocked, Message = "Lối ra bị chặn" });
        }
    }

    public static bool TryEnqueue(WorldSimulation world, ProduceUnitCommand command, ISet<int> changedBuildings, ISet<int> changedStockpiles, out string? error)
    {
        error = null;
        if (!world.Buildings.TryGetValue(command.BuildingId, out var building) || building.PlayerId != command.PlayerId)
        {
            error = "Không thể đào tạo tại công trình này";
            return false;
        }
        if (building.Status != BuildingStatus.Complete)
        {
            error = "Công trình chưa hoàn thành";
            return false;
        }
        world.TechTrees.TryGetValue(command.PlayerId, out var tree);
        string resolved = TechTreeSystem.ResolveUnit(world.Data, tree, command.UnitType);
        if (resolved != command.UnitType)
            command = command with { UnitType = resolved };
        if (!world.Data.TryGetBuilding(building.BuildingType, out var site) || !site.Trains.Contains(command.UnitType)
            || !world.Data.TryGetUnit(command.UnitType, out var unit))
        {
            error = "Công trình không đào tạo đơn vị này";
            return false;
        }
        if (unit.Age > TechTreeSystem.Current(world, command.PlayerId))
        {
            error = "Chưa tới thời đại này";
            return false;
        }
        if (building.ConstructionQueue.Count >= MaxQueue)
        {
            error = "Hàng đợi đã đầy (10/10)";
            return false;
        }
        world.Stockpiles.TryGetValue(command.PlayerId, out var pile);
        pile ??= new Stockpile { PlayerId = command.PlayerId };
        var live = pile with { CurrentPopulation = PopulationSystem.ComputeCurrentPop(world.Units.Values, command.PlayerId) };
        if (!PopulationSystem.CanProduceUnit(live, world.Buildings.Values, world.Data, command.PlayerId, command.UnitType, out var popReason))
        {
            error = popReason;
            return false;
        }
        if (!ResourceSystem.TrySpend(pile, unit.Cost, out var paid, out _))
        {
            error = Shortage(pile, unit.Cost);
            return false;
        }

        var queue = building.ConstructionQueue.ToList();
        queue.Add(new ProductionQueueItem(unit.UnitType, unit.TrainTime, unit.Cost));
        world.Buildings[command.BuildingId] = building with { ConstructionQueue = queue };
        world.Stockpiles[command.PlayerId] = paid;
        changedBuildings.Add(command.BuildingId);
        changedStockpiles.Add(command.PlayerId);
        return true;
    }

    public static bool TryCancel(WorldSimulation world, CancelProductionCommand command, ISet<int> changedBuildings, ISet<int> changedStockpiles, out string? error)
    {
        error = null;
        if (!world.Buildings.TryGetValue(command.BuildingId, out var building) || building.PlayerId != command.PlayerId)
        {
            error = "Không thể hủy tại công trình này";
            return false;
        }
        if (command.QueueIndex < 0 || command.QueueIndex >= building.ConstructionQueue.Count)
        {
            error = "Không có mục này trong hàng đợi";
            return false;
        }
        var queue = building.ConstructionQueue.ToList();
        var item = queue[command.QueueIndex];
        bool inProgress = command.QueueIndex == 0;
        queue.RemoveAt(command.QueueIndex);
        world.Stockpiles.TryGetValue(command.PlayerId, out var pile);
        pile ??= new Stockpile { PlayerId = command.PlayerId };
        world.Stockpiles[command.PlayerId] = Refund(pile, item.Cost, inProgress);
        world.Buildings[command.BuildingId] = building with
        {
            ConstructionQueue = queue,
            ProductionProgress = queue.Count == 0 ? 0f : building.ProductionProgress,
            ExitBlockedTicks = inProgress ? 0 : building.ExitBlockedTicks,
            ProductionHalted = inProgress ? false : building.ProductionHalted,
            ProductionPopulationBlocked = queue.Count > 0 && building.ProductionPopulationBlocked,
        };
        changedBuildings.Add(command.BuildingId);
        changedStockpiles.Add(command.PlayerId);
        return true;
    }

    private static void Spawn(WorldSimulation world, BuildingState building, List<ProductionQueueItem> queue, string unitType, SimVec3 point, ISet<int> changedBuildings, List<AlertEvent> alerts)
    {
        float y = world.Paths.SampleHeight(point.X, point.Z);
        var at = new SimVec3(point.X, y, point.Z);
        int unitId = world.SpawnUnit(world.Data.CreateUnitState(unitType, building.PlayerId, at));
        alerts.Add(new AlertEvent
        {
            Type = AlertEventType.ProductionComplete, EntityId = unitId, PlayerId = building.PlayerId,
            WorldPosition = at, Message = "Đào tạo xong",
        });
        queue.RemoveAt(0);
        world.Buildings[building.BuildingId] = building with
        {
            ConstructionQueue = queue,
            ProductionProgress = 0f,
            ExitBlockedTicks = 0,
            ProductionHalted = false,
            ProductionPopulationBlocked = false,
        };
        changedBuildings.Add(building.BuildingId);
    }

    private static SimVec3 ExitPoint(BuildingState building)
    {
        float c = MathF.Cos(building.RotationY);
        float s = MathF.Sin(building.RotationY);
        float x = building.ExitOffset.X * c - building.ExitOffset.Z * s;
        float z = building.ExitOffset.X * s + building.ExitOffset.Z * c;
        return new SimVec3(building.Position.X + x, building.Position.Y, building.Position.Z + z);
    }

    private static bool TryFindExit(WorldSimulation world, SimVec3 exit, float radius, out SimVec3 spot)
    {
        // Cửa có thể lệch khỏi navmesh (tường bake, ô lưới) dù cách điểm đi được chưa đầy 6 wu.
        if (TryStand(world, exit, exit, radius, out spot))
            return true;
        foreach (var candidate in Candidates(exit))
        {
            if (TryStand(world, exit, candidate, radius, out spot))
                return true;
        }
        spot = exit;
        return false;
    }

    private static bool TryStand(WorldSimulation world, SimVec3 exit, SimVec3 candidate, float radius, out SimVec3 spot)
    {
        spot = world.Paths.FindNearestReachable(candidate);
        return SimVec3.DistanceXZ(spot, exit) <= ExitSearchRadius
            && world.Paths.IsWalkable(spot)
            && Free(world, spot, radius);
    }

    private static IEnumerable<SimVec3> Candidates(SimVec3 exit)
    {
        for (float ring = 0.5f; ring <= ExitSearchRadius + 0.01f; ring += 0.5f)
        {
            for (int step = 0; step < 8; step++)
            {
                float angle = step * MathF.PI / 4f;
                yield return new SimVec3(exit.X + MathF.Cos(angle) * ring, exit.Y, exit.Z + MathF.Sin(angle) * ring);
            }
        }
    }

    private static bool Clear(WorldSimulation world, SimVec3 point, float radius) =>
        world.Paths.IsWalkable(point) && Free(world, point, radius);

    private static bool Free(WorldSimulation world, SimVec3 point, float radius)
    {
        foreach (var unit in world.Units.Values)
        {
            if (unit.Behavior == UnitBehavior.Dead || unit.CurrentHp <= 0)
                continue;
            if (SimVec3.DistanceXZ(unit.Position, point) < radius + unit.AgentRadius)
                return false;
        }
        foreach (var building in world.Buildings.Values)
        {
            if (!building.OccupiesLand || building.CurrentHp <= 0 || !world.Data.TryGetBuilding(building.BuildingType, out var def))
                continue;
            if (ResourceSystem.DistanceToFootprint(point, building.Position, def.FootprintX, def.FootprintZ) <= 0f)
                return false;
        }
        return true;
    }

    private static string Shortage(Stockpile pile, ResourceCost cost)
    {
        if (pile.Food < cost.Food)
            return $"Không đủ lương thực (thiếu {cost.Food - pile.Food})";
        if (pile.Wood < cost.Wood)
            return $"Không đủ gỗ (thiếu {cost.Wood - pile.Wood})";
        if (pile.Gold < cost.Gold)
            return $"Không đủ vàng (thiếu {cost.Gold - pile.Gold})";
        return $"Không đủ đá (thiếu {Math.Max(0, cost.Stone - pile.Stone)})";
    }

    private static Stockpile Refund(Stockpile pile, ResourceCost cost, bool half) => pile with
    {
        Food = ResourceSystem.AddToStockpile(pile.Food, half ? cost.Food / 2 : cost.Food),
        Wood = ResourceSystem.AddToStockpile(pile.Wood, half ? cost.Wood / 2 : cost.Wood),
        Gold = ResourceSystem.AddToStockpile(pile.Gold, half ? cost.Gold / 2 : cost.Gold),
        Stone = ResourceSystem.AddToStockpile(pile.Stone, half ? cost.Stone / 2 : cost.Stone),
    };
}
