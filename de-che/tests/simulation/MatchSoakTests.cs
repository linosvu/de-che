using DeChe.Core.Data;
using DeChe.Core.Map;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class MatchSoakTests
{
    private static readonly string DataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));

    [Fact]
    public void TenSkirmishesEndByAnnihilation()
    {
        Assert.True(Directory.Exists(DataDir), DataDir);
        for (int seed = 0; seed < 10; seed++)
        {
            var world = NewSkirmish(seed);
            var ticks = new TickSystem(world);
            world.AddOpponent(1, AiDifficulty.Normal);
            world.AddOpponent(2, AiDifficulty.Normal);
            GameResult? result = null;
            // Wood now fills a basic villager in 10s instead of 5s. Give the
            // economy-driven AI up to 60 game minutes; all ten seeds must still
            // actually finish by annihilation, with no skipped/assertion-free seeds.
            for (int t = 0; t < 72_000 && !world.IsFinished; t++)
            {
                if (!ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff))
                    break;
                if (diff!.GameResult is not null)
                    result = diff.GameResult;
            }
            Assert.True(world.IsFinished && result is not null,
                $"ván {seed} chưa phân thắng bại: {Snapshot(world)}");
        }
    }

    [Fact]
    public void SampleMapEndsByAnnihilation()
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(registry.Errors);
        string json = File.ReadAllText(Path.GetFullPath(Path.Combine(DataDir, "../maps/skirmish.json")));
        Assert.True(MapLoader.TryLoad(json, registry, out var map, out var errors), string.Join("; ", errors));
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        MapSpawner.Apply(world, map);
        world.AddOpponent(1, AiDifficulty.Normal);
        world.AddOpponent(2, AiDifficulty.Normal);
        var ticks = new TickSystem(world);
        GameResult? result = null;
        string midway = "";
        // Registering all new building footprints changes gathering/production
        // timing; allow a longer bounded match while retaining annihilation.
        for (int t = 0; t < 160_000 && !world.IsFinished; t++)
        {
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
            if (diff!.GameResult is not null)
                result = diff.GameResult;
            if (world.CurrentTick == 6_000)
                midway = Snapshot(world);
        }
        Assert.True(world.IsFinished && result is not null, $"{Snapshot(world)} | lúc 5 phút: {midway}");
    }

    private static string TargetInfo(WorldSimulation world, int? id)
    {
        if (id is int unitId && world.Units.TryGetValue(unitId, out var unit))
            return $"{unit.UnitType}/p{unit.PlayerId}/hp{unit.CurrentHp}/at{unit.Position.X:F2},{unit.Position.Z:F2}";
        if (id is int key && world.Buildings.TryGetValue(key, out var b))
            return $"{b.BuildingType}/{b.Status}/p{b.PlayerId}/hp{b.CurrentHp}/at{b.Position.X:F1},{b.Position.Z:F1}";
        return "unit-or-missing";
    }

    private static string Snapshot(WorldSimulation world)
    {
        string side(int player)
        {
            var troops = world.Units.Values.Where(u => u.PlayerId == player && u.UnitType != "villager").ToList();
            int villagers = world.Units.Values.Count(u => u.PlayerId == player && u.UnitType == "villager");
            string army = string.Join(" ", troops.GroupBy(u => u.UnitType).OrderBy(g => g.Key).Select(g => $"{g.Key[0]}{g.Count()}"));
            int shooting = troops.Count(u => u.AttackTargetId is int);
            var kinds = string.Join(",", world.Buildings.Values.Where(b => b.PlayerId == player).Select(b => b.BuildingType).Order());
            world.Stockpiles.TryGetValue(player, out var pile);
            int tc = world.Buildings.Values.Where(b => b.PlayerId == player && b.BuildingType == "town_center").Select(b => b.CurrentHp).FirstOrDefault();
            var foe = world.Buildings.Values.FirstOrDefault(b => b.PlayerId != player && b.BuildingType == "town_center");
            float near = foe is null ? -1f : troops.Where(u => u.UnitType == "archer").Select(u => SimVec3.DistanceXZ(u.Position, foe.Position)).DefaultIfEmpty(-1f).Min();
            string last = villagers > 2 ? "" : string.Join(" ", world.Units.Values.Where(u => u.PlayerId == player && u.UnitType == "villager").Select(u => $"({u.Position.X:0},{u.Position.Z:0})"));
            string orders = string.Join(";", troops.Take(12).Select(u =>
                $"#{u.UnitId}:{u.Behavior} pos={u.Position.X:F1},{u.Position.Z:F1} goal={u.TargetPosition.X:F1},{u.TargetPosition.Z:F1} target={u.AttackTargetId} range={u.AttackRange:F1} stuck={u.StuckTicks} cd={u.CooldownRemaining:F2} targetInfo={TargetInfo(world, u.AttackTargetId)}"));
            return $"p{player} dân {villagers}{last} quân {army} bắn {shooting} cung-tới-nhà {near:0} nhà [{kinds}] kho {pile?.Food}/{pile?.Wood}/{pile?.Gold} tc {tc} orders[{orders}]";
        }
        string knowledge = string.Join(";", world.Capture(1).Opponents.Select(ai =>
            $"p{ai.PlayerId} explored={ai.ExplorationIndex} known={string.Join(',', ai.KnownBuildings?.Select(b => b.BuildingType + '@' + b.Position.ToString()) ?? Array.Empty<string>())}"));
        return $"tick {world.CurrentTick} {side(1)} || {side(2)} || knowledge[{knowledge}]";
    }

    private static WorldSimulation NewSkirmish(int seed)
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        for (int player = 1; player <= 2; player++)
        {
            float side = player == 1 ? -1f : 1f;
            float x = side * (62f + seed * 0.05f);
            int tc = world.SpawnBuilding(new BuildingState
            {
                PlayerId = player, BuildingType = "town_center", Position = new SimVec3(x, 0f, 0f),
                Status = BuildingStatus.Complete, MaxHp = 2400, CurrentHp = 40,
            });
            world.Buildings[tc] = world.Buildings[tc] with { CurrentHp = 40 };
            for (int i = 0; i < 6; i++)
                world.SpawnUnit(registry.CreateUnitState("villager", player, new SimVec3(x + side * 6f, 0f, -3f + i)));
            if (player == seed % 2 + 1)
            {
                for (int i = 0; i < 2; i++)
                    world.SpawnUnit(registry.CreateUnitState("militiaman", player, new SimVec3(x + side * 4f, 0f, -1f + i * 2f)));
            }
            world.SpawnResource(new ResourceNodeState
            {
                Type = ResourceType.Wood, Position = new SimVec3(x, 0f, 16f), Amount = 2400, FootprintX = 1f, FootprintZ = 1f,
            });
            world.SpawnResource(new ResourceNodeState
            {
                Type = ResourceType.Food, Position = new SimVec3(x + side * 4f, 0f, 16f), Amount = -1, FootprintX = 1f, FootprintZ = 1f,
            });
            world.SpawnResource(new ResourceNodeState
            {
                Type = ResourceType.Gold, Position = new SimVec3(x - side * 4f, 0f, 16f), Amount = 400, FootprintX = 2f, FootprintZ = 2f,
            });
            world.Stockpiles[player] = new Stockpile { PlayerId = player, Food = 500, Wood = 400, Gold = 100 };
        }
        return world;
    }
}
