using DeChe.Core.Models;
using DeChe.Nodes;
using DeChe.Core.Systems;
using DeChe.Core.Movement;
using Godot;

public partial class BuildingNavigationV1Fixture : RefCounted
{
    public void configure(SimulationManager manager)
    {
        var world = manager.World!;
        var grid = WalkabilityGrid.OpenFlat(32);
        world.WalkGrid = grid;
        world.Paths = new GridBackedPathService(new StraightLinePathService(), grid);
        world.ReplaceMovement(new DefaultMovementAlgorithm(world.Paths) { MaxPlansPerTick = 2 });
    }

    public int site(SimulationManager manager, string kind, Vector3 position)
    {
        var world = manager.World!;
        var def = world.Data.Buildings[kind];
        return world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = kind, Position = new(position.X, position.Y, position.Z),
            Status = BuildingStatus.UnderConstruction, CurrentHp = 1, MaxHp = def.MaxHp,
        });
    }

    public bool walkable(SimulationManager manager, Vector3 position) =>
        manager.World!.WalkGrid?.IsWalkable(new(position.X, position.Y, position.Z)) ?? false;
}
