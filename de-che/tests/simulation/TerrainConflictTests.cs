using DeChe.Core.Map;
using DeChe.Core.Models;
using Xunit;

namespace DeChe.Core.Tests;

public class TerrainConflictTests
{
    [Theory]
    [InlineData(7, 256, 2)]
    [InlineData(11, 320, 3)]
    [InlineData(71, 384, 4)]
    [InlineData(123, 448, 6)]
    [InlineData(71, 512, 8)]
    [InlineData(321, 1024, 8)]
    public void GeneratedChannelStaysContinuousThroughEverySegmentWhileTownsStayDry(int seed, int size, int players)
    {
        var bases = MapGenerator.TownPositions(size, players);
        var terrain = MapTerrain.Generate(seed, size, size, bases);
        Assert.All(terrain.Rivers!, r => Assert.False(r.ProtectBases));
        var points = terrain.Rivers![0].Points;
        Assert.InRange(points.Length, 2, 512);
        foreach (var home in bases)
            for (int z = -8; z <= 8; z += 2)
                for (int x = -8; x <= 8; x += 2)
                {
                    Assert.False(terrain.IsWater(home.X + x, home.Z + z));
                    Assert.Equal(0f, terrain.Height(home.X + x, home.Z + z));
                }
        for (int i = 1; i < points.Length; i++)
        {
            var a = points[i - 1]; var b = points[i];
            int steps = Math.Max(1, (int)MathF.Ceiling(SimVec3.DistanceXZ(new(a.X, 0, a.Z), new(b.X, 0, b.Z))));
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                float x = a.X + (b.X - a.X) * t, z = a.Z + (b.Z - a.Z) * t;
                Assert.True(terrain.IsWater(x, z), $"Channel gap at {x},{z}; seed={seed},size={size}");
                Assert.True(terrain.Height(x, z) < 0, $"A hill filled the river at {x},{z}");
            }
        }
        foreach (var ford in terrain.Rivers.Where(r => r.Shallow))
        {
            float x = (ford.Points[0].X + ford.Points[1].X) * 0.5f;
            float z = (ford.Points[0].Z + ford.Points[1].Z) * 0.5f;
            Assert.True(terrain.IsWater(x, z));
            Assert.False(terrain.IsDeepWater(x, z));
        }
    }

    [Theory]
    [InlineData(7)]
    [InlineData(71)]
    [InlineData(123)]
    [InlineData(321)]
    public void SkirmishTownsDoNotCutHolesInTheRequestedWideRiver(int seed)
    {
        var terrain = MapTerrain.Generate(seed, 448, 448, [new(-60, 0, -60), new(60, 0, 60)], 64);
        Assert.All(terrain.Bases, home => Assert.False(terrain.IsWater(home.X, home.Z)));
        var copy = MapTerrain.Generate(seed, 448, 448, terrain.Bases, 64);
        Assert.Equal(terrain.Rivers![0].Points, copy.Rivers![0].Points);
        Assert.True(terrain.Rivers[0].Points.Average(p => p.Width) > 40);
        for (int i = 1; i < terrain.Rivers[0].Points.Length; i++)
        {
            var a = terrain.Rivers[0].Points[i - 1]; var b = terrain.Rivers[0].Points[i];
            for (int k = 0; k <= 100; k++)
                Assert.True(terrain.IsWater(a.X + (b.X - a.X) * k / 100, a.Z + (b.Z - a.Z) * k / 100));
        }
    }

    [Theory]
    [InlineData("flat")]
    [InlineData("hills")]
    [InlineData("rivers")]
    public void ExplicitEmptyChannelsNeverReactivateTheLegacyRiver(string style)
    {
        var terrain = new MapTerrain { Style = style, Rivers = [] };
        Assert.False(terrain.HasRiver);
        Assert.False(terrain.IsWater(terrain.RiverCenter(0), 0));
    }

    [Fact]
    public void ACustomChannelTakesPriorityOverHillSummitsAndBaseFlattening()
    {
        const float size = 448;
        var terrain = new MapTerrain { SizeX = (int)size, SizeZ = (int)size, Bases = [new(-60, 0, -60)], Rivers = [
            new() { Points = [new(-160, size * 0.08f, 64), new(160, size * 0.08f, 64)] }] };
        for (float x = -140; x <= 140; x += 2)
        {
            Assert.True(terrain.IsDeepWater(x, size * 0.08f));
            Assert.Equal(-1.4f, terrain.Height(x, size * 0.08f));
            Assert.Equal(-0.05f, TerrainSurface.For(terrain).Sample(x, size * 0.08f), 3);
        }
    }
}
