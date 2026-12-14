using System.Diagnostics;
using System.Text.Json;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;

var source = SaveSystem.Load(Path.GetFullPath(args[0]));
foreach (bool idle in new[] { false, true })
{
    var snapshot = idle ? source with { Opponents = [], Units = source.Units.Select(u => u with
    {
        Behavior = UnitBehavior.Idle, Combat = new CombatIntent { Stance = CombatStance.NoAttack },
        AttackTargetId = null, AttackOrdered = false, AttackMarching = false,
        GatheringResourceId = null, GatheringBuildingId = null, GatherType = null, GatherOrder = null,
        PreviousWork = null, ConstructionBuildingId = null, BuildOrder = [], FarmWorkOrder = null,
        PatrolPoints = [], Waypoints = [], TargetPosition = u.Position,
    }).ToList() } : source;
    var data = new DeChe.Core.Data.DataRegistry();
    var dataRoot = Path.GetFullPath("de-che/data");
    foreach (var file in Directory.GetFiles(Path.Combine(dataRoot,"units"),"*.json")) data.LoadUnit(file,File.ReadAllText(file));
    foreach (var file in Directory.GetFiles(Path.Combine(dataRoot,"buildings"),"*.json")) data.LoadBuilding(file,File.ReadAllText(file));
    var world = new WorldSimulation(new StraightLinePathService()) { Data = data };
    world.Restore(snapshot);
    world.ReplaceMovement(new DefaultMovementAlgorithm(world.Paths) { MaxPlansPerTick = 2, EagerJoinPaths = false });
    world.ProfileStages = true;
    for (int i=0;i<40;i++) world.ProcessTick([],2);
    world.ResetStageMs();
    int paths = world.PathRequests;
    var times = new List<double>();
    long visits=0,searches=0,goals=0;
    for (int i=0;i<240;i++)
    {
        long start=Stopwatch.GetTimestamp();
        world.ProcessTick([],2);
        visits+=world.Gathering.Visits; searches+=world.Gathering.Searches; goals+=world.Gathering.Workspace.GoalBuildCells;
        times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    times.Sort();
    Console.WriteLine(JsonSerializer.Serialize(new {
        mode=idle?"all_idle_no_ai":"saved_orders",units=world.Units.Count,buildings=world.Buildings.Count,
        mean_ms=times.Average(),p50_ms=times[times.Count/2],p99_ms=times[(int)(times.Count*.99)],max_ms=times[^1],
        path_requests=world.PathRequests-paths,
        gather_visits=visits/240.0,gather_searches=searches/240.0,goal_cells=goals/240.0,
        stages=WorldSimulation.StageNames.Select((name,i)=>(name,ms:world.StageMs[i]/240)).ToDictionary(v=>v.name,v=>v.ms)
    }));
}
