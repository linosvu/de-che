using System;
using DeChe.Core.Models;
using DeChe.Core.Systems;
using Godot;

namespace DeChe.Nodes;

// IPathService trên NavigationServer3D. Navmesh đã bake sẵn agent_radius nên bỏ qua tham số agentRadius.
// Chỉ gọi khi map đã đồng bộ (sau NavigationServer3D.map_changed), nếu không mọi query đều rỗng.
public sealed class GodotNavigationPathService : IPathService
{
    private const float WalkableToleranceXZ = 0.05f;
    private const float WalkableToleranceY = 1.0f;
    private const float StartPointEpsilon = 1e-3f;

    private readonly Rid _map;

    public GodotNavigationPathService(Rid map) => _map = map;

    public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius)
    {
        var path = NavigationServer3D.MapGetPath(_map, ToGodot(from), ToGodot(to), true);
        if (path.Length == 0)
            return null;
        // Điểm đầu là vị trí hiện tại của unit.
        int skip = path.Length > 1 && SimVec3.DistanceXZ(ToSim(path[0]), from) < StartPointEpsilon ? 1 : 0;
        var result = new SimVec3[path.Length - skip];
        for (int i = skip; i < path.Length; i++)
            result[i - skip] = ToSim(path[i]);
        return result;
    }

    public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f) =>
        ToSim(NavigationServer3D.MapGetClosestPoint(_map, ToGodot(destination)));

    public bool IsWalkable(SimVec3 position)
    {
        var closest = NavigationServer3D.MapGetClosestPoint(_map, ToGodot(position));
        float dx = closest.X - position.X, dz = closest.Z - position.Z;
        return dx * dx + dz * dz <= WalkableToleranceXZ * WalkableToleranceXZ
            && MathF.Abs(closest.Y - position.Y) <= WalkableToleranceY;
    }

    // Map M2 phẳng: lấy Y của navmesh nếu điểm nằm trên mesh, ngoài mesh trả 0. Heightmap thật thay ở M7.
    public float SampleHeight(float x, float z)
    {
        var closest = NavigationServer3D.MapGetClosestPoint(_map, new Vector3(x, 0f, z));
        float dx = closest.X - x, dz = closest.Z - z;
        return dx * dx + dz * dz <= WalkableToleranceXZ * WalkableToleranceXZ ? closest.Y : 0f;
    }

    private static Vector3 ToGodot(SimVec3 v) => new(v.X, v.Y, v.Z);
    private static SimVec3 ToSim(Vector3 v) => new(v.X, v.Y, v.Z);
}
