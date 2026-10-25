using DeChe.Core.Models;

namespace DeChe.Core.Systems;

public interface IPathService
{
    SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius);
    SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f);
    bool IsWalkable(SimVec3 position);
    float SampleHeight(float x, float z);
}

// Bản thay thế cho test và spike khi chưa có NavigationServer3D: đất phẳng, đi thẳng.
public sealed class StraightLinePathService : IPathService
{
    public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius) => new[] { to };
    public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f) => destination;
    public bool IsWalkable(SimVec3 position) => true;
    public float SampleHeight(float x, float z) => 0f;
}
