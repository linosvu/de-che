using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ConstructionTests
{
    [Fact]
    public void PlacementRejectsUnitsBuildingsAndResources()
    {
        var world = NewSite().World;
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 0f)));
        Assert.False(PlacementSystem.IsValid(world, new SimVec3(0f, 0f, 0f), "house", 1));
        Assert.True(PlacementSystem.IsValid(world, new SimVec3(6f, 0f, 0f), "house", 1));

        world.Units.Remove(villager);
        world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(6f, 0f, 0f), Amount = 10, FootprintX = 1f, FootprintZ = 1f,
        });
        Assert.False(PlacementSystem.IsValid(world, new SimVec3(6f, 0f, 0f), "house", 1));

        world.Resources.Clear();
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "house", Position = new SimVec3(6f, 0f, 0f), Status = BuildingStatus.Complete,
        });
        Assert.False(PlacementSystem.IsValid(world, new SimVec3(6f, 0f, 0f), "house", 1));
        Assert.True(PlacementSystem.IsValid(world, new SimVec3(9f, 0f, 0f), "house", 1));
    }

    [Fact]
    public void BuildSpendsWoodAndRejectsWhenShortOrBlocked()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 10 };
        ticks.Enqueue(new BuildCommand(1, new[] { villager }, "house", new SimVec3(0f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var poor));
        Assert.Empty(world.Buildings);
        Assert.Equal(10, world.Stockpiles[1].Wood);
        Assert.Contains(poor.Alerts, a => a.Message.Contains("gỗ"));

        world.Stockpiles[1] = world.Stockpiles[1] with { Wood = 25 };
        world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(0f, 0f, 0f), Amount = 5, FootprintX = 1f, FootprintZ = 1f,
        });
        ticks.Enqueue(new BuildCommand(1, new[] { villager }, "house", new SimVec3(0f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var blocked));
        Assert.Empty(world.Buildings);
        Assert.Equal(25, world.Stockpiles[1].Wood);
        Assert.Contains(blocked.Alerts, a => a.Message.Contains("Không thể đặt"));
    }

    [Fact]
    public void OneVillagerFinishesHouseAndRaisesPopCap()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(8f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 25 };
        ticks.Enqueue(new BuildCommand(1, new[] { villager }, "house", new SimVec3(0f, 0f, 0f)));

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        var site = Assert.Single(world.Buildings.Values);
        Assert.Equal(BuildingStatus.UnderConstruction, site.Status);
        Assert.Equal(1, site.CurrentHp);
        Assert.Equal(0, world.Stockpiles[1].Wood);
        Assert.Equal(0, world.Stockpiles[1].PopulationCap);
        Assert.Equal(UnitBehavior.Moving, world.Units[villager].Behavior);

        BuildingState done = site;
        for (int t = 0; t < 200 && done.Status != BuildingStatus.Complete; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            done = world.Buildings[site.BuildingId];
        }

        Assert.Equal(BuildingStatus.Complete, done.Status);
        Assert.Equal(done.MaxHp, done.CurrentHp);
        Assert.Equal(5, world.Stockpiles[1].PopulationCap);
        Assert.Equal(1, world.Stockpiles[1].CurrentPopulation);
        Assert.Equal(UnitBehavior.Idle, world.Units[villager].Behavior);
        Assert.Null(world.Units[villager].ConstructionBuildingId);
    }

    [Fact]
    public void ExtraVillagersSpeedUpToFive()
    {
        Assert.Equal(40, TicksUntilComplete(1));
        Assert.Equal(27, TicksUntilComplete(2));
        int five = TicksUntilComplete(5);
        Assert.Equal(14, five);
        Assert.Equal(five, TicksUntilComplete(6));
    }

    [Fact]
    public void CollapsedSiteRefundsHalfAndKeepsHpWhileAbandoned()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 25 };
        ticks.Enqueue(new BuildCommand(1, new[] { villager }, "house", new SimVec3(0f, 0f, 0f)));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        var site = Assert.Single(world.Buildings.Values);
        int hp = site.CurrentHp;
        world.Units.Remove(villager);
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(hp, world.Buildings[site.BuildingId].CurrentHp);
        Assert.Equal(BuildingStatus.UnderConstruction, world.Buildings[site.BuildingId].Status);

        world.Buildings[site.BuildingId] = world.Buildings[site.BuildingId] with { CurrentHp = 0 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.NotNull(diff);
        Assert.Empty(world.Buildings);
        Assert.Equal(new[] { site.BuildingId }, diff!.RemovedBuildingIds);
        Assert.Equal(12, world.Stockpiles[1].Wood);
    }

    [Fact]
    public void PopCapCountsOnlyCompleteBuildingsAndNeverDeletesUnits()
    {
        var (world, ticks) = NewSite();
        world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 4f)));
        int standing = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "house", Position = new SimVec3(0f, 0f, 8f), Status = BuildingStatus.Complete,
        });
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "house", Position = new SimVec3(8f, 0f, 8f),
            Status = BuildingStatus.UnderConstruction, CurrentHp = 4, MaxHp = 41,
        });
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(1, world.Stockpiles[1].CurrentPopulation);
        Assert.Equal(5, world.Stockpiles[1].PopulationCap);
        Assert.True(PopulationSystem.CanProduceUnit(
            world.Stockpiles[1], world.Buildings.Values, world.Data, 1, "villager", out _));

        world.Buildings[standing] = world.Buildings[standing] with { Status = BuildingStatus.Destroyed };
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Single(world.Units);
        Assert.Equal(0, world.Stockpiles[1].PopulationCap);
        Assert.False(PopulationSystem.CanProduceUnit(
            world.Stockpiles[1], world.Buildings.Values, world.Data, 1, "villager", out var reason));
        Assert.Equal("Dân số đã đạt giới hạn (1/0)", reason);

        var many = Enumerable.Range(0, 41).Select(i => new BuildingState
        {
            BuildingId = i, PlayerId = 1, BuildingType = "house", Status = BuildingStatus.Complete,
        });
        Assert.Equal(200, PopulationSystem.ComputePopCap(many, world.Data, 1));
    }

    [Fact]
    public void RepairHealsAtHalfTheBuildRateAndIdlesWhenFull()
    {
        Assert.Equal(40, TicksUntilRepaired(1, 21));
        Assert.Equal(20, TicksUntilRepaired(2, 21));
    }

    [Fact]
    public void DamagedBuildingDoesNotHealByItself()
    {
        var (world, ticks) = NewSite();
        int site = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "house", Position = SimVec3.Zero, Status = BuildingStatus.Complete,
            MaxHp = 41, CurrentHp = 21,
        });
        for (int t = 0; t < 40; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(21, world.Buildings[site].CurrentHp);
    }

    [Fact]
    public void RepairRejectsASoundBuilding()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        int sound = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "house", Position = SimVec3.Zero, Status = BuildingStatus.Complete,
            MaxHp = 41, CurrentHp = 41,
        });
        ticks.Enqueue(new RepairCommand(1, new[] { villager }, sound));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var full));
        Assert.NotNull(full);
        Assert.Contains(full!.Alerts, a => a.Message.Contains("không cần sửa"));
        Assert.False(world.Units[villager].IsRepairing);

    }

    [Fact]
    public void AVillagerCanReturnToAnUnfinishedBuilding()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 25 };
        ticks.Enqueue(new BuildCommand(1, new[] { villager }, "house", new SimVec3(0f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        var site = Assert.Single(world.Buildings.Values);
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        int left = world.Buildings[site.BuildingId].CurrentHp;
        Assert.True(left > 1);

        ticks.Enqueue(new MoveCommand(1, new[] { villager }, new SimVec3(12f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Null(world.Units[villager].ConstructionBuildingId);
        Assert.Equal(left, world.Buildings[site.BuildingId].CurrentHp);

        ticks.Enqueue(new RepairCommand(1, new[] { villager }, site.BuildingId));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var back));
        Assert.DoesNotContain(back!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal(site.BuildingId, world.Units[villager].ConstructionBuildingId);
        Assert.False(world.Units[villager].IsRepairing);
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.Buildings[site.BuildingId].CurrentHp > left);
    }

    [Fact]
    public void CtrlClicksBuildFoundationsInOrder()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 100 };
        var ids = new[] { villager };
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(0f, 0f, 0f), Append: true));
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(8f, 0f, 0f), Append: true));
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(16f, 0f, 0f), Append: true));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        int first = BuildingAt(world, 0f);
        int second = BuildingAt(world, 8f);
        int third = BuildingAt(world, 16f);
        Assert.Equal(first, world.Units[villager].ConstructionBuildingId);
        Assert.Equal(new[] { second, third }, world.Units[villager].BuildOrder);
        Assert.Equal(25, world.Stockpiles[1].Wood);

        for (int t = 0; t < 80 && world.Buildings[first].Status != BuildingStatus.Complete; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[first].Status);
        Assert.Equal(second, world.Units[villager].ConstructionBuildingId);
        Assert.Equal(new[] { third }, world.Units[villager].BuildOrder);

        for (int t = 0; t < 160 && world.Buildings[second].Status != BuildingStatus.Complete; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[second].Status);
        Assert.Equal(third, world.Units[villager].ConstructionBuildingId);
        Assert.Empty(world.Units[villager].BuildOrder);
    }

    [Fact]
    public void APlainBuildReplacesTheQueue()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 100 };
        var ids = new[] { villager };
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(0f, 0f, 0f), Append: true));
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(8f, 0f, 0f), Append: true));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        int first = BuildingAt(world, 0f);

        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(16f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(BuildingAt(world, 16f), world.Units[villager].ConstructionBuildingId);
        Assert.Empty(world.Units[villager].BuildOrder);
        Assert.Equal(BuildingStatus.UnderConstruction, world.Buildings[first].Status);

        ticks.Enqueue(new MoveCommand(1, ids, new SimVec3(12f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Null(world.Units[villager].ConstructionBuildingId);
        Assert.Empty(world.Units[villager].BuildOrder);
    }

    [Fact]
    public void ALostQueuedSiteIsSkipped()
    {
        var (world, ticks) = NewSite();
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 75 };
        var ids = new[] { villager };
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(0f, 0f, 0f), Append: true));
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(8f, 0f, 0f), Append: true));
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(16f, 0f, 0f), Append: true));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        int first = BuildingAt(world, 0f);
        int lost = BuildingAt(world, 8f);
        int third = BuildingAt(world, 16f);
        world.Buildings[lost] = world.Buildings[lost] with { CurrentHp = 0 };

        for (int t = 0; t < 80 && world.Buildings[first].Status != BuildingStatus.Complete; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[first].Status);
        Assert.False(world.Buildings.ContainsKey(lost));
        Assert.Equal(third, world.Units[villager].ConstructionBuildingId);
        Assert.Empty(world.Units[villager].BuildOrder);
    }

    private static int BuildingAt(WorldSimulation world, float x, float z = 0f) =>
        world.Buildings.Values.Single(b => b.Position.X == x && b.Position.Z == z).BuildingId;

    private static int TicksUntilRepaired(int villagers, int startHp)
    {
        var (world, ticks) = NewSite();
        int site = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "house", Position = SimVec3.Zero, Status = BuildingStatus.Complete,
            MaxHp = 41, CurrentHp = startHp,
        });
        var ids = new int[villagers];
        for (int i = 0; i < villagers; i++)
            ids[i] = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        ticks.Enqueue(new RepairCommand(1, ids, site));
        for (int t = 1; t <= 80; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            if (world.Buildings[site].CurrentHp >= world.Buildings[site].MaxHp)
            {
                Assert.Equal(UnitBehavior.Idle, world.Units[ids[0]].Behavior);
                Assert.False(world.Units[ids[0]].IsRepairing);
                return t;
            }
        }
        return -1;
    }

    private static int TicksUntilComplete(int villagers)
    {
        var (world, ticks) = NewSite();
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 25 };
        var ids = new int[villagers];
        for (int i = 0; i < villagers; i++)
            ids[i] = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        ticks.Enqueue(new BuildCommand(1, ids, "house", new SimVec3(0f, 0f, 0f)));
        for (int t = 1; t <= 80; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            if (world.Buildings.Values.Any(b => b.Status == BuildingStatus.Complete))
                return t;
        }
        return -1;
    }

    private static (WorldSimulation World, TickSystem Ticks) NewSite()
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 3.5, "cooldown": 2.0,
          "damage_bonus": {}, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadBuilding("house", """
        {
          "building_type": "house", "display_name": "Nhà", "age": "bronze", "max_hp": 41,
          "armor": 0, "cost": { "wood": 25 }, "build_time": 2, "size_class": "small",
          "footprint": { "x": 2.0, "z": 2.0 }, "collision_size": { "x": 2, "y": 2, "z": 2 },
          "interaction_radius": 2.0, "population_cap": 5, "drop_off": [], "trains": [],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        return (world, new TickSystem(world));
    }
}
