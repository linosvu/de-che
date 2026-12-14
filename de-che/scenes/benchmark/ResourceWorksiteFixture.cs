using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;

// Real simulation and renderer: two sites share one camp, for each resource.
public partial class ResourceWorksiteFixture : RefCounted
{
    private readonly System.Collections.Generic.Dictionary<int, (int Site, int First)> _workers = new();
    private readonly System.Collections.Generic.HashSet<int> _resumed = new();
    private bool _failed;

    public void configure(SimulationManager manager)
    {
        var world = manager.World!;
        var grid = WalkabilityGrid.OpenFlat(80);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        world.WalkGrid = grid;
        world.Paths = paths;
        world.ReplaceMovement(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 4 });
        int lane = 0;
        foreach (var type in new[] { ResourceType.Wood, ResourceType.Food, ResourceType.Gold, ResourceType.Stone })
        {
            float z = -45 + lane * 30;
            world.SpawnBuilding(new BuildingState { BuildingType = "town_center", PlayerId = 1,
                Position = new(0, 0, z), Status = BuildingStatus.Complete, MaxHp = 2400, CurrentHp = 2400 });
            for (int group = 0; group < 2; group++)
            {
                int site = 100 + lane * 2 + group;
                float x = group == 0 ? -18 : 12;
                int first = world.SpawnResource(new ResourceNodeState { Type = type, WorksiteId = site,
                    Position = new(x, 0, z), Amount = 10 });
                for (int i = 1; i <= 4; i++)
                    world.SpawnResource(new ResourceNodeState { Type = type, WorksiteId = site,
                        Position = new(x + (group == 0 ? -2 : 2) * i, 0, z), Amount = 1000 });
                int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new(x - 2, 0, z - 1)));
                _workers[worker] = (site, first);
                manager.submit_command("gather", new Godot.Collections.Dictionary
                {
                    ["player_id"] = 1, ["unit_ids"] = new int[] { worker }, ["resource_id"] = first,
                });
            }
            lane++;
        }
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
    }

    public Godot.Collections.Dictionary poll(SimulationManager manager)
    {
        var world = manager.World!;
        foreach (var (id, expected) in _workers)
        {
            var unit = world.Units[id];
            if (world.CurrentTick > 1 && unit.GatherWorksiteId != expected.Site) _failed = true;
            if (unit.GatheringResourceId is int target && world.Resources.TryGetValue(target, out var source)
                && source.WorksiteId != expected.Site) _failed = true;
            if (unit.CarriedAmount == 0 && unit.GatheringResourceId != expected.First && unit.GatherDropOffId is null)
                _resumed.Add(id);
        }
        var pile = world.Stockpiles[1];
        return new() { ["failed"] = _failed, ["resumed"] = _resumed.Count,
            ["wood"] = pile.Wood, ["food"] = pile.Food, ["gold"] = pile.Gold, ["stone"] = pile.Stone,
            ["searches"] = world.Gathering.Searches, ["visits"] = world.Gathering.Visits,
            ["complete"] = !_failed && _resumed.Count == 8 && pile.Wood >= 20 && pile.Food >= 20 && pile.Gold >= 20 && pile.Stone >= 20 };
    }
}
