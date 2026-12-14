using DeChe.Core.Models;

namespace DeChe.Core.Systems;

public interface IPathService
{
    SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius);
    SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f);
    bool IsWalkable(SimVec3 position);
    float SampleHeight(float x, float z);
    // Walking obstacles (trees, walls, water) are not automatically projectile
    // blockers. Terrain can occlude a shot independently of navigation.
    bool HasLineOfFire(SimVec3 from, SimVec3 to)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(SimVec3.DistanceXZ(from, to) / 0.5f));
        for (int i = 1; i < steps; i++)
        {
            float t = i / (float)steps;
            float x = from.X + (to.X - from.X) * t;
            float z = from.Z + (to.Z - from.Z) * t;
            if (SampleHeight(x, z) > from.Y + (to.Y - from.Y) * t + 1f)
                return false;
        }
        return true;
    }
}

// Bản thay thế cho test và spike khi chưa có NavigationServer3D: đất phẳng, đi thẳng.
public sealed class StraightLinePathService : IPathService
{
    public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius) => new[] { to };
    public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f) => destination;
    public bool IsWalkable(SimVec3 position) => true;
    public float SampleHeight(float x, float z) => 0f;
}
