using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Map;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class TerrainGroundingTests
{
    private static WorldSimulation World()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        var terrain = MapTerrain.Generate(7, 256, 256, []);
        var grid = WalkabilityGrid.OpenFlat(128);
        terrain.Apply(grid);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        return new WorldSimulation(paths) { Data = data, Terrain = terrain, WalkGrid = grid };
    }

    [Fact]
    public void DryRiverBanksUseTheVisibleSurfaceInsteadOfTheSubmergedRiverbed()
    {
        var world = World();
        var terrain = world.Terrain!;
        var surface = TerrainSurface.For(terrain);
        int checkedBanks = 0;
        for (float z = -110; z < 110; z += 2)
            for (float x = -110; x < 110; x += 2)
            {
                if (!terrain.IsWater(x, z) && terrain.Height(x, z) < -0.9f)
                {
                    checkedBanks++;
                    float height = world.Paths.SampleHeight(x, z);
                    Assert.True(height >= -0.05f);
                    Assert.Equal(surface.Sample(x, z), height);
                }
            }
        Assert.True(checkedBanks > 0);
    }

    [Fact]
    public void NearestWalkableEndpointKeepsTheHillElevation()
    {
        var world = World();
        var point = new SimVec3(-58, 0, 20);
        world.WalkGrid!.SetBlocked(point.X, point.Z, 0.4f, 0.4f);
        var nearby = world.WalkGrid.FindNearestWalkable(point);
        Assert.True(nearby.Y > 1);
        Assert.Equal(world.Paths.SampleHeight(nearby.X, nearby.Z), nearby.Y);
    }

    [Fact]
    public void CrowdSeparationReprojectsMovingAndIdleWorkersToTheGround()
    {
        var world = World();
        var workers = Enumerable.Range(0, 12).Select(i => world.SpawnUnit(world.Data.CreateUnitState("villager", 1,
            new SimVec3(-42 + (i % 3) * 0.1f, 0, 20 + (i / 3) * 0.1f)))).ToArray();
        var moving = workers.Take(8).ToArray();
        for (int tick = 0; tick < 180; tick++)
        {
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new MoveCommand(1, moving, new SimVec3(-73, 0, 20)) } : [], 1);
            foreach (int id in workers)
            {
                var pos = world.Units[id].Position;
                Assert.InRange(MathF.Abs(pos.Y - world.Paths.SampleHeight(pos.X, pos.Z)), 0, 0.001f);
            }
        }
    }

    [Fact]
    public void LoadingOldSubmergedUnitsFixesTheirHeightBeforeTheNextTick()
    {
        var world = World();
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(-58, 0, 20)));
        world.Units[id] = world.Units[id] with { Position = world.Units[id].Position with { Y = -1.31f }, CurrentHp = 16, CarriedAmount = 13 };
        var snapshot = SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(0)));
        var loaded = World();
        loaded.Restore(snapshot);
        Assert.Equal(world.Units[id].Position.X, loaded.Units[id].Position.X);
        Assert.Equal(world.Units[id].Position.Z, loaded.Units[id].Position.Z);
        Assert.Equal(loaded.Paths.SampleHeight(-58, 20), loaded.Units[id].Position.Y);
        Assert.Equal(16, loaded.Units[id].CurrentHp);
        Assert.Equal(13, loaded.Units[id].CarriedAmount);
        Assert.Equal(0, loaded.CurrentTick);
    }

    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public void SurfaceVerticesAndTriangleInteriorsUseTheSameBoundedHeightField(int size)
    {
        var terrain = MapTerrain.Generate(71, size, size, []);
        var surface = TerrainSurface.For(terrain);
        Assert.InRange(surface.Side, 65, 513);
        for (int z = 0; z < surface.Side; z += 13)
            for (int x = 0; x < surface.Side; x += 13)
            {
                float wx = ((float)x / (surface.Side - 1) - 0.5f) * size;
                float wz = ((float)z / (surface.Side - 1) - 0.5f) * size;
                Assert.InRange(MathF.Abs(surface.Sample(wx, wz) - Math.Max(-0.05f, terrain.Height(wx, wz))), 0, 0.0001f);
            }
    }
}
