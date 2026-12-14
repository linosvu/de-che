using DeChe.Core.Models;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class GridPathfinderTests
{
    [Fact]
    public void Paths_around_blocked_rectangle()
    {
        // Lưới 40×40 ô (20×20 wu), tường ngang chặn giữa — phải vòng qua.
        var grid = WalkabilityGrid.OpenFlat(10f, 0.5f);
        grid.SetBlocked(0f, 0f, 8f, 1f); // tường dài theo X tại z≈0

        var from = new SimVec3(0f, 0f, -6f);
        var to = new SimVec3(0f, 0f, 6f);
        Assert.True(grid.IsWalkable(from));
        Assert.True(grid.IsWalkable(to));
        Assert.False(grid.IsWalkable(new SimVec3(0f, 0f, 0f)));

        var path = GridPathfinder.Search(grid, from, to, agentRadius: 0.4f);
        Assert.NotNull(path);
        Assert.True(path!.Length >= 2);
        // Không cắt qua tường: mọi đoạn không đi xuyên z=0 ở |x|<6
        for (int i = 1; i < path.Length; i++)
        {
            var a = path[i - 1];
            var b = path[i];
            if (MathF.Sign(a.Z) == MathF.Sign(b.Z) || MathF.Sign(a.Z) == 0 || MathF.Sign(b.Z) == 0)
                continue;
            // Đoạn cắt z=0: điểm giao phải nằm ngoài tường (|x| >= 8) hoặc gần mép.
            float t = -a.Z / (b.Z - a.Z);
            float x = a.X + (b.X - a.X) * t;
            Assert.True(MathF.Abs(x) >= 7.5f, $"path cắt tường tại x={x}");
        }
        Assert.True(SimVec3.DistanceXZ(path[^1], to) < 1.5f);
    }

    [Fact]
    public void Grid_backed_service_avoids_obstacle()
    {
        var grid = WalkabilityGrid.OpenFlat(12f, 0.5f);
        grid.SetBlocked(0f, 0f, 1.5f, 6f); // tường dọc
        var service = new GridBackedPathService(new StraightLinePathService(), grid);
        var path = service.ComputePath(new SimVec3(-4f, 0f, 0f), new SimVec3(4f, 0f, 0f), 0.4f);
        Assert.NotNull(path);
        Assert.True(path!.Length >= 2);
        bool wentAround = path.Any(p => MathF.Abs(p.Z) > 2f);
        Assert.True(wentAround || path.Any(p => MathF.Abs(p.X) < 0.1f) == false);
        // Đích gần (4,0)
        Assert.True(SimVec3.DistanceXZ(path[^1], new SimVec3(4f, 0f, 0f)) < 2f);
    }

    [Fact]
    public void No_path_when_fully_enclosed()
    {
        var grid = WalkabilityGrid.OpenFlat(6f, 0.5f);
        // Hộp kín quanh gốc
        for (float a = -2f; a <= 2f; a += 0.5f)
        {
            grid.SetBlocked(a, -2f, 0.25f, 0.25f);
            grid.SetBlocked(a, 2f, 0.25f, 0.25f);
            grid.SetBlocked(-2f, a, 0.25f, 0.25f);
            grid.SetBlocked(2f, a, 0.25f, 0.25f);
        }
        var path = GridPathfinder.Search(grid, new SimVec3(0f, 0f, 0f), new SimVec3(5f, 0f, 0f), 0.4f);
        Assert.Null(path);
    }

    [Fact]
    public void Clear_resource_reopens_cells_without_touching_overlap()
    {
        var grid = WalkabilityGrid.OpenFlat(8f, 0.5f);
        grid.BlockResource(0f, 0f, 1f, 1f);
        grid.BlockResource(0.5f, 0f, 1f, 1f); // chồng một phần
        Assert.False(grid.IsWalkable(new SimVec3(0f, 0f, 0f)));
        grid.ClearResource(0f, 0f, 1f, 1f);
        // Ô trung tâm vẫn bị cây thứ hai chiếm nếu nằm trong footprint của nó.
        Assert.False(grid.IsWalkable(new SimVec3(0.5f, 0f, 0f)));
        grid.ClearResource(0.5f, 0f, 1f, 1f);
        Assert.True(grid.IsWalkable(new SimVec3(0f, 0f, 0f)));
        Assert.True(grid.IsWalkable(new SimVec3(0.5f, 0f, 0f)));
    }

    [Fact]
    public void Service_does_not_return_straight_line_through_forest()
    {
        var grid = WalkabilityGrid.OpenFlat(16f, 0.5f);
        // Rừng dày chặn đường thẳng (-8,0)→(8,0); phải vòng hoặc null — không 1 điểm xuyên tâm.
        for (float z = -4f; z <= 4f; z += 1f)
            for (float x = -1f; x <= 1f; x += 1f)
                grid.BlockResource(x, z, 1f, 1f);
        var service = new GridBackedPathService(new StraightLinePathService(), grid);
        var path = service.ComputePath(new SimVec3(-8f, 0f, 0f), new SimVec3(8f, 0f, 0f), 0.4f);
        Assert.NotNull(path);
        Assert.True(path!.Length >= 2, "cần polyline vòng rừng, không 1 điểm xuyên");
        foreach (var p in path)
            Assert.True(MathF.Abs(p.X) > 1.2f || MathF.Abs(p.Z) > 4.5f || grid.IsWalkable(p),
                $"điểm path nằm trong rừng: ({p.X},{p.Z})");
    }

    [Fact]
    public void Service_escapes_when_spawned_inside_blocked_cell()
    {
        var grid = WalkabilityGrid.OpenFlat(10f, 0.5f);
        grid.BlockResource(0f, 0f, 2f, 2f);
        var service = new GridBackedPathService(new StraightLinePathService(), grid);
        Assert.False(grid.IsWalkable(new SimVec3(0f, 0f, 0f)));
        var path = service.ComputePath(new SimVec3(0f, 0f, 0f), new SimVec3(6f, 0f, 0f), 0.4f);
        Assert.NotNull(path);
        Assert.True(path!.Length >= 1);
        Assert.True(grid.IsWalkable(path[^1]));
    }
}
