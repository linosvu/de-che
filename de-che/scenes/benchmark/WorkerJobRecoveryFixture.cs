using System.Collections.Generic;
using System.Linq;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;

public partial class WorkerJobRecoveryFixture : RefCounted
{
    private readonly Dictionary<int, int> _workers = new();
    private readonly List<int> _camps = new();
    private readonly HashSet<int> _resumed = new();
    private int _builder;
    private bool _startedBuild, _finishedBuild, _failed;
    public void configure(SimulationManager manager)
    {
        var w = manager.World!;
        var grid = WalkabilityGrid.OpenFlat(85);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        w.WalkGrid = grid; w.Paths = paths;
        w.ReplaceMovement(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 8 });
        w.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 10000, Food = 10000 };
        int lane = 0;
        foreach (var type in new[] { ResourceType.Wood, ResourceType.Food, ResourceType.Gold, ResourceType.Stone })
        {
            float z = -45 + lane * 30;
            string camp = type == ResourceType.Wood ? "lumber_camp" : type == ResourceType.Food ? "mill" : "mining_camp";
            w.SpawnBuilding(new BuildingState { BuildingType = camp, PlayerId = 1, Position = new(-20,0,z+7),
                Status = BuildingStatus.Complete, CurrentHp = 600, MaxHp = 600 });
            if (lane > 0) _camps.Add(w.SpawnBuilding(new BuildingState { BuildingType = camp, PlayerId = 1, Position = new(0,0,z+8),
                Status = BuildingStatus.UnderConstruction, CurrentHp = 1, MaxHp = 600 }));
            int first = w.SpawnResource(new ResourceNodeState { Type = type, Position = new(2,0,z), Amount = 2, WorksiteId = 100 + lane });
            w.SpawnResource(new ResourceNodeState { Type = type, Position = new(24,0,z), Amount = 1000, WorksiteId = 200 + lane });
            var group = new List<int>();
            for (int i = 0; i < 2; i++)
            {
                int id = w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,z-i)));
                _workers[id] = 200 + lane; group.Add(id);
                if (lane == 0 && i == 0) _builder = id;
            }
            manager.submit_command("gather", new Godot.Collections.Dictionary { ["player_id"] = 1, ["unit_ids"] = group.ToArray(), ["resource_id"] = first });
            lane++;
        }
    }
    public Godot.Collections.Dictionary poll(SimulationManager manager)
    {
        var w = manager.World!;
        if (w.CurrentTick >= 8 && !_startedBuild)
        {
            _startedBuild = true;
            manager.submit_command("build", new Godot.Collections.Dictionary { ["player_id"] = 1,
                ["unit_ids"] = new[] {_builder}, ["building_type"] = "lumber_camp", ["position"] = new Vector3(0,0,-37) });
        }
        if (w.Units[_builder].ConstructionBuildingId is int site)
        {
            var b = w.Buildings[site];
            w.Buildings[site] = b with { CurrentHp = b.MaxHp - 1, BuildCredit = b.MaxHp - 1.01f };
        }
        if (_startedBuild && w.CurrentTick > 10 && w.Units[_builder].ConstructionBuildingId is null)
            _finishedBuild = w.Buildings.Values.Any(b => b.BuildingType == "lumber_camp" && b.Position.X == 0 && b.Status == BuildingStatus.Complete);
        if (w.CurrentTick >= 40)
            foreach (int id in _camps) w.Buildings[id] = w.Buildings[id] with { Status = BuildingStatus.Complete, CurrentHp = 600 };
        foreach (var (id, _) in _workers)
            if (w.CurrentTick > 1 && w.Units[id].PreviousWork is null) _failed = true;
        foreach (var pair in _workers)
            if (w.Units[pair.Key].GatherWorksiteId == pair.Value && w.Units[pair.Key].Behavior == UnitBehavior.Gathering) _resumed.Add(pair.Key);
        int resumed = _resumed.Count;
        return new() { ["failed"] = _failed, ["resumed"] = resumed, ["builder_finished"] = _finishedBuild,
            ["searches"] = w.Gathering.Searches, ["visits"] = w.Gathering.Visits,
            ["complete"] = !_failed && _finishedBuild && resumed == 8 };
    }
}
