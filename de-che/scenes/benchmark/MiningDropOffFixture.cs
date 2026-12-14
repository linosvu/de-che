using System.Collections.Generic;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;

public partial class MiningDropOffFixture : RefCounted
{
    private readonly Dictionary<int, int> _camps = new();
    private readonly Dictionary<int, (int Cargo, SimVec3 Position)> _previous = new();
    private readonly Dictionary<int, int> _deposits = new();
    private bool _failed;

    public void configure(SimulationManager manager)
    {
        var world = manager.World!;
        var grid = WalkabilityGrid.OpenFlat(64);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        world.WalkGrid = grid;
        world.Paths = paths;
        world.ReplaceMovement(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 4 });
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        foreach (var type in new[] { ResourceType.Gold, ResourceType.Stone })
        {
            bool gold = type == ResourceType.Gold;
            // Actual reported camp positions translated by (+90,+20).
            var campPosition = gold ? new SimVec3(-.3048f, 0, -4.7023f) : new SimVec3(18.5931f, 0, 1.9165f);
            int camp = world.SpawnBuilding(new BuildingState { BuildingType = "mining_camp", PlayerId = 1,
                Position = campPosition, Status = BuildingStatus.Complete, MaxHp = 600, CurrentHp = 600 });
            var at = gold ? new SimVec3(2, 0, 0) : new SimVec3(24, 0, -2);
            int source = world.SpawnResource(new ResourceNodeState { Type = type, WorksiteId = gold ? 1 : 2,
                Position = at, Amount = 1000, FootprintX = 4, FootprintZ = 4 });
            for (int i = 0; i < 2; i++)
            {
                var position = gold ? new SimVec3(5.25f, 0, -.25f + i * 1.5f) : new SimVec3(21.75f + i, 0, -5);
                int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, position));
                world.Units[id] = world.Units[id] with { GatheringResourceId = source, GatherType = type,
                    GatherWorksiteId = gold ? 1 : 2, GatherAnchor = at, CarriedAmount = 10, CarriedResourceType = type };
                _camps[id] = camp;
                _previous[id] = (10, position);
                _deposits[id] = 0;
            }
        }
    }

    public Godot.Collections.Dictionary poll(SimulationManager manager)
    {
        var world = manager.World!;
        int total = 0, least = int.MaxValue;
        foreach (var (id, camp) in _camps)
        {
            var unit = world.Units[id];
            if (unit.GatherDropOffId is int target && target != camp) _failed = true;
            var last = _previous[id];
            if (last.Cargo > 0 && unit.CarriedAmount == 0)
            {
                if (ResourceSystem.DistanceToFootprint(last.Position, world.Buildings[camp].Position, 4, 4) > 1.0001f) _failed = true;
                _deposits[id]++;
            }
            _previous[id] = (unit.CarriedAmount, unit.Position);
            total += _deposits[id];
            least = System.Math.Min(least, _deposits[id]);
        }
        return new() { ["failed"] = _failed, ["complete"] = !_failed && least >= 3,
            ["deposits"] = total, ["gold"] = world.Stockpiles[1].Gold, ["stone"] = world.Stockpiles[1].Stone,
            ["searches"] = world.Gathering.Searches, ["visits"] = world.Gathering.Visits };
    }
}
