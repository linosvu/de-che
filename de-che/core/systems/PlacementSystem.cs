using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Land reservations are independent of walking obstacles: active fields are
// traversable but cannot be built over. Depleted fields may be replaced.
public static class PlacementSystem
{
    public static bool IsValid(WorldSimulation world, SimVec3 position, string buildingType, int playerId)
    {
        if (playerId <= 0 || world.Data is null || !world.Data.TryGetBuilding(buildingType, out var def))
            return false;
        if (def.FootprintX <= 0f || def.FootprintZ <= 0f)
            return false;
        if (world.WalkGrid is { } grid)
        {
            float low = float.MaxValue, high = float.MinValue;
            float inset=buildingType=="stone_wall"?.001f:0;
            for (float z = -def.FootprintZ * 0.5f+inset; z <= def.FootprintZ * 0.5f-inset; z += grid.CellSize)
                for (float x = -def.FootprintX * 0.5f+inset; x <= def.FootprintX * 0.5f-inset; x += grid.CellSize)
                {
                    var p = new SimVec3(position.X + x, position.Y, position.Z + z);
                    if (!grid.IsWalkable(p) || world.Terrain?.IsWater(p.X, p.Z) == true) return false;
                    float height = grid.SampleHeight(p);
                    low = Math.Min(low, height);
                    high = Math.Max(high, height);
                }
            if (high - low > 0.8f) return false;
        }

        foreach (var unit in world.Units.Values)
        {
            if (unit.Behavior == UnitBehavior.Dead || unit.CurrentHp <= 0)
                continue;
            if (HitsCircle(position, def.FootprintX, def.FootprintZ, unit.Position, unit.AgentRadius))
                return false;
        }

        foreach (var building in world.Buildings.Values)
        {
            if (!building.OccupiesLand)
                continue;
            if (!world.Data.TryGetBuilding(building.BuildingType, out var other))
                continue;
            if (HitsBox(position, def.FootprintX, def.FootprintZ, building.Position, other.FootprintX, other.FootprintZ))
                return false;
        }

        foreach (var node in world.Resources.Values)
        {
            if (node.Amount <= 0)
                continue;
            if (HitsBox(position, def.FootprintX, def.FootprintZ, node.Position, node.FootprintX, node.FootprintZ))
                return false;
        }

        return true;
    }

    private static bool HitsCircle(SimVec3 center, float sizeX, float sizeZ, SimVec3 point, float radius)
    {
        float x = Math.Clamp(point.X, center.X - sizeX * 0.5f, center.X + sizeX * 0.5f);
        float z = Math.Clamp(point.Z, center.Z - sizeZ * 0.5f, center.Z + sizeZ * 0.5f);
        float dx = point.X - x, dz = point.Z - z;
        return dx * dx + dz * dz < radius * radius;
    }

    internal static bool HitsBox(SimVec3 a, float ax, float az, SimVec3 b, float bx, float bz) =>
        Math.Abs(a.X - b.X) < (ax + bx) * 0.5f && Math.Abs(a.Z - b.Z) < (az + bz) * 0.5f;
}
