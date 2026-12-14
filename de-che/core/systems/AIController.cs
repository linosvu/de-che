using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Đối thủ chỉ đọc state công khai và trả lệnh. Không ghi unit, nhà hay kho.
public class AIController
{
    public const float DefendRadius = 120f;
    public const int AttackWaveTicks = 3 * 60 * 20;
    public const float GathererRatio = 0.4f;
    public const int MinimumVillagers = 6;

    private static readonly (float X, float Z)[] BuildSpots =
    {
        (8f, 0f), (-8f, 0f), (0f, 8f), (0f, -8f),
        (8f, 8f), (8f, -8f), (-8f, 8f), (-8f, -8f),
        (12f, 0f), (-12f, 0f), (0f, 12f), (0f, -12f),
        (12f, 6f), (12f, -6f), (-12f, 6f), (-12f, -6f),
    };

    private int _lastAttackTick = int.MinValue / 2;
    private readonly SortedDictionary<int, ObservedBuilding> _knownBuildings = new();
    public IReadOnlyCollection<ObservedBuilding> KnownBuildings => _knownBuildings.Values;
    public int ExplorationIndex { get; private set; }
    public void RestoreKnowledge(IEnumerable<ObservedBuilding>? buildings, int explorationIndex)
    {
        _knownBuildings.Clear();
        foreach (var building in buildings ?? Array.Empty<ObservedBuilding>()) _knownBuildings[building.BuildingId] = building;
        ExplorationIndex = explorationIndex;
    }

    public AIController(AiDifficulty difficulty) => Difficulty = difficulty;

    public int LastAttackTick => _lastAttackTick;

    public void RestoreWave(int tick) => _lastAttackTick = tick;

    public AiDifficulty Difficulty { get; }

    public int IntervalTicks => Difficulty == AiDifficulty.Easy ? 10 : 5;

    public IReadOnlyList<IGameCommand> DecideActions(WorldSimulation world, int playerId, int currentTick)
    {
        try
        {
            return Plan(world, playerId, currentTick);
        }
        catch (Exception ex)
        {
            world.ReportAlert(new AlertEvent
            {
                Type = AlertEventType.Error,
                EntityId = playerId,
                Message = "AI bỏ lượt: " + ex.Message,
            });
            return Array.Empty<IGameCommand>();
        }
    }

    protected virtual IReadOnlyList<IGameCommand> Plan(WorldSimulation world, int playerId, int currentTick)
    {
        var commands = new List<IGameCommand>();
        // Strategic decisions use the configured cadence; combat still advances every tick.
        if (currentTick > 1 && currentTick % IntervalTicks != 0) return commands;
        Observe(world, playerId);
        var villagers = OwnUnits(world, playerId).Where(u => IsVillager(world, u)).ToList();
        var military = OwnUnits(world, playerId).Where(u => IsMilitary(world, u)).ToList();
        // Mất nhà chính thì lấy công trình còn lại làm mốc (dựng lại TC, luyện quân ở doanh trại) thay vì đứng im.
        var home = OwnTownCenter(world, playerId) ?? OwnFallbackBase(world, playerId);
        if (home is not null)
            Defend(world, playerId, home, military, commands);

        if (currentTick % IntervalTicks != 0)
            return commands;

        int builder = 0;
        if (home is not null && TryPlanBuilding(world, playerId, home, villagers, out var build, out builder))
            commands.Add(build);
        if (home is not null)
            AssignGatherers(world, playerId, home.Position, villagers, builder, commands);
        if (home is not null)
            TryTrain(world, playerId, home, villagers, commands);
        TryAdvanceAge(world, playerId, commands);
        TryAttack(world, playerId, home, military, currentTick, commands);
        return commands;
    }

    private static void TryAdvanceAge(WorldSimulation world, int playerId, List<IGameCommand> commands)
    {
        if (!world.TechTrees.TryGetValue(playerId, out var tree))
            tree = new TechTreeState { PlayerId = playerId };
        if (tree.IsAdvancingAge || tree.CurrentAge == Age.Imperial)
            return;
        world.Stockpiles.TryGetValue(playerId, out var pile);
        pile ??= new Stockpile { PlayerId = playerId };
        if (!TechTreeSystem.CanAdvanceAge(tree.CurrentAge, pile, world.Buildings.Values, world.Data, playerId, out _))
            return;
        commands.Add(new AdvanceAgeCommand(playerId));
    }

    private void Defend(WorldSimulation world, int playerId, BuildingState home, List<UnitState> military, List<IGameCommand> commands)
    {
        // DecideActions ngoài ProcessTick (test) → lưới trống; dựng lại.
        if (world.UnitGrid.Count == 0)
            world.RebuildSpatialIndexes();
        if (!world.TryNearestEnemy(playerId, home.Position, DefendRadius, out int threatId, out _,
                id => world.Units.TryGetValue(id, out var enemy) && IsObserved(world, playerId, enemy.Position))
            || !world.Units.TryGetValue(threatId, out var threat) || threat.CurrentHp <= 0)
            return;
        var soldier = military
            .Where(u => !u.AttackOrdered)
            .OrderBy(u => SimVec3.DistanceXZ(u.Position, threat.Position))
            .ThenBy(u => u.UnitId)
            .FirstOrDefault();
        if (soldier is null)
            return;
        commands.Add(new AttackCommand(playerId, new[] { soldier.UnitId }, threat.UnitId));
    }

    private bool TryPlanBuilding(
        WorldSimulation world, int playerId, BuildingState home, List<UnitState> villagers,
        out BuildCommand command, out int builderId)
    {
        command = new BuildCommand(playerId, Array.Empty<int>(), "", SimVec3.Zero);
        builderId = 0;
        var builder = villagers
            .Where(u => u.ConstructionBuildingId is null)
            .OrderBy(u => u.GatheringResourceId is null && u.GatheringBuildingId is null ? 0 : 1)
            .ThenBy(u => u.UnitId)
            .FirstOrDefault();
        if (builder is null)
            return false;

        world.Stockpiles.TryGetValue(playerId, out var pile);
        pile ??= new Stockpile { PlayerId = playerId };
        int pop = PopulationSystem.ComputeCurrentPop(world.Units.Values, playerId);
        int cap = PopulationSystem.ComputePopCap(world.Buildings.Values, world.Data, playerId);
        int queued = QueuedCount(world, playerId);
        bool houseRising = world.Buildings.Values.Any(b =>
            b.PlayerId == playerId && b.BuildingType == "house" && b.Status == BuildingStatus.UnderConstruction);
        bool needTownCenter = !Owns(world, playerId, "town_center")
            && world.Data.TryGetBuilding("town_center", out var townDef) && CanAfford(pile, townDef.Cost);
        bool needHouse = cap > 0 && !houseRising && pop + queued >= cap - 1
            && world.Data.TryGetBuilding("house", out var house) && CanAfford(pile, house.Cost);
        bool needLumber = NeedDropOff(world, playerId, "lumber_camp", pile)
            && HasNode(world, home.Position, ResourceType.Wood);
        bool needMine = NeedDropOff(world, playerId, "mining_camp", pile)
            && (HasNode(world, home.Position, ResourceType.Gold) || HasNode(world, home.Position, ResourceType.Stone));
        bool needFarm = NeedFarm(world, playerId, home.Position, pile);
        bool needBarracks = !Owns(world, playerId, "barracks")
            && world.Data.TryGetBuilding("barracks", out var barracks) && CanAfford(pile, barracks.Cost);
        bool needRange = TechTreeSystem.Current(world, playerId) >= Age.Feudal
            && world.Buildings.Values.Any(b => b.PlayerId == playerId && b.BuildingType == "barracks" && b.Status == BuildingStatus.Complete)
            && !Owns(world, playerId, "archery_range")
            && world.Data.TryGetBuilding("archery_range", out var range) && CanAfford(pile, range.Cost);
        bool needStable = TechTreeSystem.Current(world, playerId) >= Age.Feudal
            && !Owns(world, playerId, "stable")
            && world.Data.TryGetBuilding("stable", out var stable) && CanAfford(pile, stable.Cost);
        bool needBlacksmith = TechTreeSystem.Current(world, playerId) >= Age.Feudal
            && !Owns(world, playerId, "blacksmith")
            && world.Data.TryGetBuilding("blacksmith", out var forge) && CanAfford(pile, forge.Cost);
        string kind = needTownCenter ? "town_center"
            : needHouse ? "house"
            : needLumber ? "lumber_camp"
            : needMine ? "mining_camp"
            : needFarm ? "farm"
            : needBarracks ? "barracks"
            : needRange ? "archery_range"
            : needStable ? "stable"
            : needBlacksmith ? "blacksmith"
            : "";
        SimVec3 anchor = home.Position;
        if (kind == "lumber_camp")
            anchor = NearestNode(world, home.Position, ResourceType.Wood)?.Position ?? home.Position;
        else if (kind == "mining_camp")
            anchor = NearestNode(world, home.Position, ResourceType.Gold)?.Position
                ?? NearestNode(world, home.Position, ResourceType.Stone)?.Position
                ?? home.Position;
        if (kind == "" || !TrySpot(world, playerId, anchor, kind, out var spot))
            return false;
        builderId = builder.UnitId;
        command = new BuildCommand(playerId, new[] { builder.UnitId }, kind, spot);
        return true;
    }

    private static void AssignGatherers(
        WorldSimulation world, int playerId, SimVec3 home, List<UnitState> villagers, int builderId, List<IGameCommand> commands)
    {
        var types = new List<ResourceType>();
        if (HasSource(world, playerId, home, ResourceType.Food))
            types.Add(ResourceType.Food);
        if (HasSource(world, playerId, home, ResourceType.Wood))
            types.Add(ResourceType.Wood);
        if (HasSource(world, playerId, home, ResourceType.Gold))
            types.Add(ResourceType.Gold);
        if (HasSource(world, playerId, home, ResourceType.Stone))
            types.Add(ResourceType.Stone);
        if (types.Count == 0)
            return;

        var idle = villagers
            .Where(u => u.UnitId != builderId && u.ConstructionBuildingId is null && u.GatheringResourceId is null && u.GatheringBuildingId is null)
            .OrderBy(u => u.UnitId)
            .ToList();
        for (int i = 0; i < idle.Count; i++)
        {
            var type = types[i % types.Count];
            if (!TrySource(world, playerId, home, type, out int resourceId, out int buildingId))
                continue;
            commands.Add(new GatherCommand(playerId, new[] { idle[i].UnitId }, resourceId, buildingId));
        }
    }

    private static void TryTrain(
        WorldSimulation world, int playerId, BuildingState home, List<UnitState> villagers, List<IGameCommand> commands)
    {
        world.Stockpiles.TryGetValue(playerId, out var pile);
        pile ??= new Stockpile { PlayerId = playerId };
        int pop = PopulationSystem.ComputeCurrentPop(world.Units.Values, playerId);
        int cap = PopulationSystem.ComputePopCap(world.Buildings.Values, world.Data, playerId);
        int queued = QueuedCount(world, playerId);
        if (cap <= 0 || pop + queued >= cap)
            return;

        int queuedVillagers = QueuedOfType(world, playerId, "villager");
        int workers = villagers.Count + queuedVillagers;
        int total = Math.Max(1, pop + queued);
        bool needVillagers = workers < MinimumVillagers || workers / (float)total < GathererRatio;
        bool homeTrainsVillagers = world.Data.TryGetBuilding(home.BuildingType, out var homeDef) && homeDef.Trains.Contains("villager");
        if (needVillagers && homeTrainsVillagers)
        {
            if (home.Status == BuildingStatus.Complete && home.ConstructionQueue.Count < 2
                && world.Data.TryGetUnit("villager", out var villager) && CanAfford(pile, villager.Cost))
                commands.Add(new ProduceUnitCommand(playerId, home.BuildingId, "villager"));
            return;
        }

        var camp = world.Buildings.Values
            .Where(b => b.PlayerId == playerId && b.BuildingType == "barracks" && b.Status == BuildingStatus.Complete && b.ConstructionQueue.Count < 2)
            .OrderBy(b => b.BuildingId)
            .FirstOrDefault();
        if (camp is null)
            return;
        int militia = CountType(world, playerId, "militiaman");
        int spears = CountType(world, playerId, "spearman");
        int archers = CountType(world, playerId, "archer");
        bool houseRising = world.Buildings.Values.Any(b =>
            b.PlayerId == playerId && b.BuildingType == "house" && b.Status == BuildingStatus.UnderConstruction);
        bool keepWoodForHouse = !houseRising && pop + queued >= cap - 1
            && world.Data.TryGetBuilding("house", out var house)
            && pile.Wood < house.Cost.Wood + 25;
        var range = world.Buildings.Values
            .Where(b => b.PlayerId == playerId && b.BuildingType == "archery_range" && b.Status == BuildingStatus.Complete && b.ConstructionQueue.Count < 2)
            .OrderBy(b => b.BuildingId)
            .FirstOrDefault();
        if (range is not null && archers < militia
            && world.Data.TryGetUnit("archer", out var archer) && CanAfford(pile, archer.Cost))
        {
            commands.Add(new ProduceUnitCommand(playerId, range.BuildingId, "archer"));
            return;
        }
        if (spears < militia && !keepWoodForHouse
            && world.Data.TryGetUnit("spearman", out var spear) && CanAfford(pile, spear.Cost))
        {
            commands.Add(new ProduceUnitCommand(playerId, camp.BuildingId, "spearman"));
            return;
        }
        if (world.Data.TryGetUnit("militiaman", out var troop) && CanAfford(pile, troop.Cost))
            commands.Add(new ProduceUnitCommand(playerId, camp.BuildingId, "militiaman"));
    }

    private void TryAttack(
        WorldSimulation world, int playerId, BuildingState? home, List<UnitState> military, int currentTick, List<IGameCommand> commands)
    {
        var center = _knownBuildings.Values.Where(b => b.BuildingType == "town_center")
            .OrderBy(b => SimVec3.DistanceXZ(b.Position, home?.Position ?? military.FirstOrDefault()?.Position ?? SimVec3.Zero))
            .ThenBy(b => b.BuildingId).FirstOrDefault();
        if (center is null && NearestEnemy(world, playerId, home?.Position ?? SimVec3.Zero) is null && _knownBuildings.Count == 0)
        {
            Scout(world, playerId, home, military, commands);
            return;
        }
        var investigation = center ?? _knownBuildings.Values.FirstOrDefault();
        bool targetJustFound = investigation is not null && IsObserved(world, playerId, investigation.Position)
            && military.Any(u => u.Combat is { Order: UnitOrder.AttackMove, Goal: SimVec3 goal }
                && SimVec3.DistanceXZ(goal, investigation.Position) < 2f);
        if (currentTick - _lastAttackTick < AttackWaveTicks && !targetJustFound) return;
        // Địch còn nhà chính thì gom đủ 5 quân; mất nhà chính rồi thì truy quét bằng mọi quân có sẵn.
        int minArmy = center is null ? 1 : 5;
        if (military.Count < minArmy)
            return;
        int target;
        int[] ids;
        SimVec3? investigate = null;
        if (center is not null)
        {
            bool visible = IsObserved(world, playerId, center.Position);
            var safe = visible && world.Buildings.TryGetValue(center.BuildingId, out var live)
                ? military.Where(u => Outranges(world, u, live)).Select(u => u.UnitId).ToArray()
                : Array.Empty<int>();
            ids = safe.Length >= 5 ? safe : military.Select(u => u.UnitId).ToArray();
            target = center.BuildingId;
            if (!visible) investigate = center.Position;
        }
        else
        {
            var enemy = NearestEnemy(world, playerId, home?.Position ?? military[0].Position);
            if (enemy is null)
            {
                var known = _knownBuildings.Values.OrderBy(b => b.BuildingId).FirstOrDefault();
                if (known is null) { Scout(world, playerId, home, military, commands); return; }
                target = known.BuildingId;
                if (!IsObserved(world, playerId, known.Position)) investigate = known.Position;
            }
            else target = enemy.UnitId;
            ids = military.Select(u => u.UnitId).ToArray();
        }
        if (ids.Length < minArmy)
            return;
        _lastAttackTick = currentTick;
        // Chia đợt ≤ MaxFormationGroup — tránh một lệnh kéo cả quân vào IssueGroup đắt.
        const int wave = 25;
        for (int i = 0; i < ids.Length; i += wave)
        {
            int take = Math.Min(wave, ids.Length - i);
            var slice = new int[take];
            Array.Copy(ids, i, slice, 0, take);
            commands.Add(investigate is SimVec3 position
                ? new AttackMoveCommand(playerId, slice, position) : new AttackCommand(playerId, slice, target));
        }
    }

    // Mốc thay nhà chính: doanh trại trước, rồi công trình hoàn chỉnh bất kỳ.
    private static BuildingState? OwnFallbackBase(WorldSimulation world, int playerId) =>
        world.Buildings.Values
            .Where(b => b.PlayerId == playerId && b.Status == BuildingStatus.Complete && b.CurrentHp > 0)
            .OrderBy(b => b.BuildingType == "barracks" ? 0 : 1)
            .ThenBy(b => b.BuildingId)
            .FirstOrDefault();

    // Đứng ngoài tầm bắn của nhà thì mới tính là bao vây được. Nhà không bắn thì quân nào cũng vào được.
    private static bool Outranges(WorldSimulation world, UnitState unit, BuildingState building)
    {
        if (!world.Data.TryGetBuilding(building.BuildingType, out var def) || def.Attack is not { } attack || attack.Range <= 0f)
            return true;
        float half = 0.5f * MathF.Min(def.FootprintX, def.FootprintZ);
        float stand = half + MathF.Max(0.2f, unit.AttackRange - 0.15f);
        return stand > attack.Range;
    }

    private static BuildingState? OwnTownCenter(WorldSimulation world, int playerId) =>
        world.Buildings.Values
            .Where(b => b.PlayerId == playerId && b.BuildingType == "town_center" && b.CurrentHp > 0 && b.Status != BuildingStatus.Destroyed)
            .OrderBy(b => b.BuildingId)
            .FirstOrDefault();

    private static UnitState? NearestEnemy(WorldSimulation world, int playerId, SimVec3 from) =>
        world.Units.Values
            .Where(u => u.PlayerId != playerId && u.CurrentHp > 0 && IsObserved(world, playerId, u.Position))
            .OrderBy(u => SimVec3.DistanceXZ(u.Position, from))
            .ThenBy(u => u.UnitId)
            .FirstOrDefault();

    private void Observe(WorldSimulation world, int playerId)
    {
        foreach (var building in world.Buildings.Values)
            if (building.PlayerId != playerId && building.CurrentHp > 0 && IsObserved(world, playerId, building.Position))
                _knownBuildings[building.BuildingId] = new(building.BuildingId, building.BuildingType, building.Position);
        foreach (var known in _knownBuildings.Values.ToArray())
            if (IsObserved(world, playerId, known.Position)
                && (!world.Buildings.TryGetValue(known.BuildingId, out var live) || live.CurrentHp <= 0 || live.PlayerId == playerId))
                _knownBuildings.Remove(known.BuildingId);
    }

    public static bool IsObserved(WorldSimulation world, int playerId, SimVec3 position)
    {
        if (world.FogStates.Any(f => f.PlayerId == playerId))
            return FogOfWarSystem.IsVisible(world, playerId, position);
        // First decision may precede the first fog publication. Never treat an
        // uninitialized fog buffer as knowledge of the entire map.
        return world.Units.Values.Any(u => u.PlayerId == playerId && u.CurrentHp > 0
                && SimVec3.DistanceXZ(u.Position, position) <= u.LineOfSight)
            || world.Buildings.Values.Any(b => b.PlayerId == playerId && b.CurrentHp > 0
                && world.Data.TryGetBuilding(b.BuildingType, out var def)
                && SimVec3.DistanceXZ(b.Position, position) <= (def.LineOfSight > 0 ? def.LineOfSight : Data.DataRegistry.DefaultLineOfSight));
    }

    private void Scout(WorldSimulation world, int playerId, BuildingState? home, List<UnitState> military, List<IGameCommand> commands)
    {
        var scout = military.Where(u => !u.AttackOrdered && u.Behavior == UnitBehavior.Idle
                && CombatIntent.Of(u).Stance is CombatStance.Aggressive or CombatStance.Defensive)
            .OrderByDescending(u => u.LineOfSight).ThenBy(u => u.UnitId).FirstOrDefault();
        if (scout is null) return;
        float half = world.WalkGrid is { } grid ? grid.Width * grid.CellSize * 0.5f : FogOfWarSystem.DefaultHalfExtent;
        int cell = ExplorationIndex++;
        var origin = home?.Position ?? new SimVec3(military.Average(u => u.Position.X), 0, military.Average(u => u.Position.Z));
        var destination = cell == 0
            ? new SimVec3(-origin.X, 0, -origin.Z)
            : ExplorationPoint(cell - 1, half, Math.Clamp(scout.LineOfSight, 6f, 12f));
        destination = world.Paths.FindNearestReachable(destination);
        commands.Add(new AttackMoveCommand(playerId, new[] { scout.UnitId }, destination));
    }

    private static SimVec3 ExplorationPoint(int index, float half, float step)
    {
        // Expand from the map center instead of sending every scout to a far
        // corner first. Perimeters cover the whole map, including off-axis bases.
        int maxRing = Math.Max(1, (int)MathF.Ceiling((half - 1f) / step));
        int diameter = maxRing * 2 + 1;
        index %= diameter * diameter - 1;
        int ring = 1;
        while (index >= ring * 8) { index -= ring * 8; ring++; }
        int edge = index / (ring * 2), along = index % (ring * 2);
        var (x, z) = edge switch
        {
            0 => (ring, along - ring), 1 => (ring - along, ring),
            2 => (-ring, ring - along), _ => (along - ring, -ring),
        };
        return new(Math.Clamp(x * step, -half + 1, half - 1), 0, Math.Clamp(z * step, -half + 1, half - 1));
    }

    private const float FoodRadius = 40f;

    private static bool Owns(WorldSimulation world, int playerId, string kind) =>
        world.Buildings.Values.Any(b => b.PlayerId == playerId && b.BuildingType == kind && b.Status != BuildingStatus.Destroyed);

    private static bool NeedDropOff(WorldSimulation world, int playerId, string kind, Stockpile pile) =>
        !Owns(world, playerId, kind) && world.Data.TryGetBuilding(kind, out var def) && CanAfford(pile, def.Cost);

    private static bool NeedFarm(WorldSimulation world, int playerId, SimVec3 home, Stockpile pile)
    {
        if (world.Buildings.Values.Any(b => b.PlayerId == playerId && b.BuildingType == "farm"
                && b.Status != BuildingStatus.Destroyed && b.CurrentHp > 0 && b.FoodRemaining != 0)
            || !world.Data.TryGetBuilding("farm", out var farm) || !CanAfford(pile, farm.Cost))
            return false;
        return !world.Resources.Values.Any(n =>
            n.Type == ResourceType.Food && n.Amount > 0 && SimVec3.DistanceXZ(n.Position, home) <= FoodRadius);
    }

    private static bool HasNode(WorldSimulation world, SimVec3 home, ResourceType type) =>
        NearestNode(world, home, type) is not null;

    private static ResourceNodeState? NearestNode(WorldSimulation world, SimVec3 home, ResourceType type)
    {
        ResourceNodeState? best = null;
        float dist = float.MaxValue;
        foreach (var node in world.Resources.Values.OrderBy(n => n.ResourceId))
        {
            if (node.Type != type || node.Amount == 0)
                continue;
            float d = SimVec3.DistanceXZ(node.Position, home);
            if (d >= dist)
                continue;
            dist = d;
            best = node;
        }
        return best;
    }

    private static readonly (float X, float Z)[] CampSpots =
    {
        (4f, 0f), (-4f, 0f), (0f, 4f), (0f, -4f),
        (4f, 4f), (4f, -4f), (-4f, 4f), (-4f, -4f),
    };

    private static bool TrySpot(WorldSimulation world, int playerId, SimVec3 home, string kind, out SimVec3 spot)
    {
        var spots = kind is "lumber_camp" or "mining_camp" ? CampSpots.Concat(BuildSpots) : BuildSpots;
        foreach (var (x, z) in spots)
        {
            spot = new SimVec3(home.X + x, home.Y, home.Z + z);
            if (PlacementSystem.IsValid(world, spot, kind, playerId))
                return true;
        }
        spot = SimVec3.Zero;
        return false;
    }

    private static bool HasSource(WorldSimulation world, int playerId, SimVec3 home, ResourceType type) =>
        TrySource(world, playerId, home, type, out _, out _);

    private static bool TrySource(WorldSimulation world, int playerId, SimVec3 home, ResourceType type, out int resourceId, out int buildingId)
    {
        resourceId = 0;
        buildingId = 0;
        float best = float.MaxValue;
        foreach (var node in world.Resources.Values.OrderBy(n => n.ResourceId))
        {
            if (node.Type != type || node.Amount == 0)
                continue;
            float dist = SimVec3.DistanceXZ(node.Position, home);
            if (dist >= best)
                continue;
            best = dist;
            resourceId = node.ResourceId;
            buildingId = 0;
        }
        if (type == ResourceType.Food)
        {
            foreach (var building in world.Buildings.Values.OrderBy(b => b.BuildingId))
            {
                if (building.PlayerId != playerId || building.Status != BuildingStatus.Complete || building.CurrentHp <= 0)
                    continue;
                if (!world.Data.TryGetBuilding(building.BuildingType, out var def) || def.FoodPerTick <= 0 || building.FoodRemaining == 0)
                    continue;
                float dist = SimVec3.DistanceXZ(building.Position, home);
                if (dist >= best)
                    continue;
                best = dist;
                resourceId = 0;
                buildingId = building.BuildingId;
            }
        }
        return resourceId > 0 || buildingId > 0;
    }

    private static IEnumerable<UnitState> OwnUnits(WorldSimulation world, int playerId) =>
        world.Units.Values.Where(u => u.PlayerId == playerId && u.CurrentHp > 0).OrderBy(u => u.UnitId);

    private static bool IsVillager(WorldSimulation world, UnitState unit) =>
        world.Data.TryGetUnit(unit.UnitType, out var def) && def.IsGatherer;

    private static bool IsMilitary(WorldSimulation world, UnitState unit) =>
        world.Data.TryGetUnit(unit.UnitType, out var def) && def.CanAttack && !def.IsGatherer;

    private static int QueuedCount(WorldSimulation world, int playerId) =>
        world.Buildings.Values.Where(b => b.PlayerId == playerId).Sum(b => b.ConstructionQueue.Count);

    private static int CountType(WorldSimulation world, int playerId, string unitType) =>
        world.Units.Values.Count(u => u.PlayerId == playerId && u.CurrentHp > 0 && u.UnitType == unitType)
        + QueuedOfType(world, playerId, unitType);

    private static int QueuedOfType(WorldSimulation world, int playerId, string unitType) =>
        world.Buildings.Values.Where(b => b.PlayerId == playerId).Sum(b => b.ConstructionQueue.Count(q => q.EntityType == unitType));

    private static bool CanAfford(Stockpile pile, ResourceCost cost) =>
        ResourceSystem.TrySpend(pile, cost, out _, out _);
}
