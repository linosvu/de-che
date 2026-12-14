using CsCheck;
using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ProductionQueueTests
{
    [Fact]
    public void QueueNeverExceedsTen()
    {
        Gen.Int[0, 20].Sample(count =>
        {
            var (world, ticks, yard) = NewYard(trainTime: 1f, food: 20_000);
            for (int i = 0; i < count; i++)
                ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
            int accepted = Math.Min(count, ProductionQueueSystem.MaxQueue);
            Assert.Equal(accepted, world.Buildings[yard].ConstructionQueue.Count);
            Assert.Equal(20_000 - 50 * accepted, world.Stockpiles[1].Food);
            Assert.Empty(world.Units);
            if (count > ProductionQueueSystem.MaxQueue)
                Assert.Contains(diff!.Alerts, a => a.Message != null && a.Message.Contains("Hàng đợi đã đầy (10/10)"));
        }, iter: 21);
    }

    [Fact]
    public void TrainingStartsOnTheNextTickAndTheNextItemFollows()
    {
        var (world, ticks, yard) = NewYard(trainTime: 0.05f, food: 200);
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(0.05f, world.Buildings[yard].ConstructionQueue[0].TimeRemaining);
        Assert.Empty(world.Units);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        var first = Assert.Single(world.Units.Values);
        Assert.Equal("villager", first.UnitType);
        Assert.Single(world.Buildings[yard].ConstructionQueue);
        Assert.Equal(0.05f, world.Buildings[yard].ConstructionQueue[0].TimeRemaining);
        world.Units[first.UnitId] = first with { Position = new SimVec3(30f, 0f, 30f) };

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(2, world.Units.Count);
        Assert.Empty(world.Buildings[yard].ConstructionQueue);
        Assert.Equal(100, world.Stockpiles[1].Food);
    }

    [Fact]
    public void ShortageNamesTheMissingAmountAndPopCapBlocksTraining()
    {
        var (world, ticks, yard) = NewYard(trainTime: 1f, food: 10);
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var poor));
        Assert.Contains(poor!.Alerts, a => a.Message == "Không đủ lương thực (thiếu 40)");
        Assert.Empty(world.Buildings[yard].ConstructionQueue);
        Assert.Equal(10, world.Stockpiles[1].Food);

        for (int i = 0; i < 10; i++)
            world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(20f + i, 0f, 0f)));
        world.Stockpiles[1] = world.Stockpiles[1] with { Food = 50 };
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var capped));
        Assert.Contains(capped!.Alerts, a => a.Message == "Dân số đã đạt giới hạn (10/10)");
        Assert.Equal(50, world.Stockpiles[1].Food);
    }

    [Fact]
    public void CancelRefundsFullPriceBeforeStartAndHalfWhileTraining()
    {
        var (world, ticks, yard) = NewYard(trainTime: 1f, food: 200);
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(100, world.Stockpiles[1].Food);

        ticks.Enqueue(new CancelProductionCommand(1, yard, 1));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(150, world.Stockpiles[1].Food);
        Assert.Single(world.Buildings[yard].ConstructionQueue);
        Assert.True(world.Buildings[yard].ConstructionQueue[0].TimeRemaining < 1f);

        ticks.Enqueue(new CancelProductionCommand(1, yard, 0));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(175, world.Stockpiles[1].Food);
        Assert.Empty(world.Buildings[yard].ConstructionQueue);
    }

    [Fact]
    public void BlockedExitWaitsThenSpawnsNearbyAndResumesWhenTheGateOpens()
    {
        var gate = new GatePath();
        var (world, ticks, yard) = NewYard(trainTime: 0.05f, food: 50, paths: gate);
        int blocker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, ExitOf(world, yard)));
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        for (int t = 0; t < 10; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Single(world.Units);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(2, world.Units.Count);
        var born = world.Units.Values.Single(u => u.UnitId != blocker);
        Assert.True(SimVec3.DistanceXZ(born.Position, world.Units[blocker].Position) >= 0.8f);

        var closed = new GatePath { Open = false };
        var (blockedWorld, blockedTicks, blockedYard) = NewYard(trainTime: 0.05f, food: 50, paths: closed);
        blockedTicks.Enqueue(new ProduceUnitCommand(1, blockedYard, "villager"));
        for (int t = 0; t < 10; t++)
            blockedTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.True(blockedTicks.TryAdvance(TickSystem.BaseTickSeconds, out var halted));
        Assert.Empty(blockedWorld.Units);
        Assert.True(blockedWorld.Buildings[blockedYard].ProductionHalted);
        Assert.Contains(halted!.Alerts, a => a.Message.Contains("Lối ra bị chặn"));

        closed.Open = true;
        blockedTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Single(blockedWorld.Units);
        Assert.False(blockedWorld.Buildings[blockedYard].ProductionHalted);
    }

    [Fact]
    public void ExitOffTheMeshSnapsToTheNearestWalkablePointWithinSix()
    {
        var paths = new NarrowSnapPath();
        var (world, ticks, yard) = NewYard(trainTime: 0.05f, food: 50, paths: paths);
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "villager"));
        for (int t = 0; t < 10; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Empty(world.Units);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        var born = Assert.Single(world.Units.Values);
        Assert.True(paths.IsWalkable(born.Position));
        Assert.True(SimVec3.DistanceXZ(born.Position, ExitOf(world, yard)) <= ProductionQueueSystem.ExitSearchRadius);
        Assert.False(world.Buildings[yard].ProductionHalted);
    }

    private static SimVec3 ExitOf(WorldSimulation world, int buildingId)
    {
        var building = world.Buildings[buildingId];
        return new SimVec3(building.Position.X + building.ExitOffset.X, 0f, building.Position.Z + building.ExitOffset.Z);
    }

    private static (WorldSimulation World, TickSystem Ticks, int Yard) NewYard(float trainTime, int food, IPathService? paths = null)
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", $$"""
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 3.5, "cooldown": 2.0,
          "damage_bonus": {}, "cost": { "food": 50 }, "train_time": {{trainTime.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadBuilding("town_center", """
        {
          "building_type": "town_center", "display_name": "Nhà", "age": "bronze", "max_hp": 400,
          "armor": 0, "cost": {}, "build_time": 1, "size_class": "large",
          "footprint": { "x": 2.0, "z": 2.0 }, "collision_size": { "x": 2, "y": 2, "z": 2 },
          "interaction_radius": 2.0, "population_cap": 10, "drop_off": [], "trains": ["villager"],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(paths ?? new StraightLinePathService()) { Data = registry };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = food };
        int yard = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Position = SimVec3.Zero, Status = BuildingStatus.Complete,
            ExitOffset = new SimVec3(0f, 0f, 2f),
        });
        return (world, new TickSystem(world), yard);
    }

    // Mặt đất chỉ nhận đúng một điểm lệch 0,15 wu khỏi cửa. Lưới tìm 0,5 wu không chạm điểm đó.
    private sealed class NarrowSnapPath : IPathService
    {
        private static readonly SimVec3 Gate = new(0.15f, 0f, 2f);

        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius) => new[] { to };
        public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4f) => Gate;
        public bool IsWalkable(SimVec3 position) => SimVec3.DistanceXZ(position, Gate) <= 0.05f;
        public float SampleHeight(float x, float z) => 0f;
    }

    private sealed class GatePath : IPathService
    {
        public bool Open { get; set; } = true;

        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius) => new[] { to };
        public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4f) => destination;
        public bool IsWalkable(SimVec3 position) => Open;
        public float SampleHeight(float x, float z) => 0f;
    }
}
