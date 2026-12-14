using DeChe.Core.Models;

namespace DeChe.Core.Systems;

public enum ResourceSearchStatus { Found, Empty, Unreachable, Deferred }

// One multi-goal search, rather than an A* query for every tree. Goals are
// walkable work positions around the footprint, never the blocked node center.
public static class ResourceSearch
{
    public const float SelectionRadius = 24f;
    public const float RetargetRadius = 48f;
    private const int MaxVisits = 40_000;
    private readonly record struct WorkGoal(ResourceNodeState Node, SimVec3 Point, float FinalLeg);

    public static ResourceNodeState? Find(IEnumerable<ResourceNodeState> resources, UnitState worker,
        ResourceType type, SimVec3 anchor, float radius, int? exclude, WalkabilityGrid? grid, out SimVec3 approach)
        => Find(resources, worker, type, anchor, radius, exclude, grid, out approach, out _, out _);

    public static ResourceNodeState? Find(IEnumerable<ResourceNodeState> resources, UnitState worker,
        ResourceType type, SimVec3 anchor, float radius, int? exclude, WalkabilityGrid? grid, out SimVec3 approach,
        out ResourceSearchStatus status, out int visits, int maxVisits = MaxVisits,
        Func<SimVec3, float>? penalty = null, Func<ResourceNodeState, float>? interactionRadius = null,
        ResourceSearchWorkspace? workspace = null, int searchSlice = 4_000)
    {
        approach = worker.Position;
        visits = 0;
        status = ResourceSearchStatus.Empty;
        var candidates = resources.Where(n => n.Type == type && n.Amount != 0 && n.ResourceId != exclude
            && ResourceSystem.DistanceToFootprint(anchor, n.Position, n.FootprintX, n.FootprintZ) <= radius)
            .OrderBy(n => n.ResourceId).ToArray();
        if (candidates.Length == 0) { workspace?.FinishSearch(worker.UnitId); return null; }
        status = ResourceSearchStatus.Unreachable;
        if (grid is null)
        {
            var nearest = candidates.OrderBy(n => ResourceSystem.DistanceToFootprint(worker.Position, n.Position, n.FootprintX, n.FootprintZ)
                + (penalty?.Invoke(ResourceSystem.StandPoint(worker, n.Position, n.FootprintX, n.FootprintZ)) ?? 0))
                .ThenBy(n => n.ResourceId).First();
            approach = ResourceSystem.StandPoint(worker, nearest.Position, nearest.FootprintX, nearest.FootprintZ);
            status = ResourceSearchStatus.Found;
            return nearest;
        }
        int pad = Math.Max(0, (int)MathF.Ceiling(worker.AgentRadius / grid.CellSize));
        if (!GridPathfinder.FindNearestClear(grid, worker.Position, pad, 6, out int sx, out int sz))
        { workspace?.FinishSearch(worker.UnitId); return null; }
        var goals = new Dictionary<int, WorkGoal>();
        int minX = grid.Width, maxX = 0, minZ = grid.Depth, maxZ = 0;
        foreach (var node in candidates)
        {
            float range = interactionRadius?.Invoke(node) ?? ResourceSystem.InteractionRadius;
            var geometry = BuildApproaches(grid, node, pad, range, interactionRadius is not null);
            IEnumerable<ResourceApproach> available;
            if (workspace is not null)
            {
                if (!workspace.TryGet(grid, node, pad, range, interactionRadius is not null, () => geometry, out var cached))
                { status = ResourceSearchStatus.Deferred; return null; }
                available = cached;
            }
            else available = geometry.Where(p => p.HasValue).Select(p => p!.Value);
            foreach (var cell in available)
            {
                int index = cell.Cell;
                var goal = new WorkGoal(node, cell.Point, cell.FinalLeg);
                if (!goals.TryGetValue(index, out var old)
                    || (goal.Point != old.Point && goal.FinalLeg + (penalty?.Invoke(goal.Point) ?? 0)
                        < old.FinalLeg + (penalty?.Invoke(old.Point) ?? 0))) goals[index] = goal;
                int x = index % grid.Width, z = index / grid.Width;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
            }
        }
        if (goals.Count == 0) { workspace?.FinishSearch(worker.UnitId); return null; }
        float Heuristic(int x, int z)
        {
            int dx = x < minX ? minX - x : Math.Max(0, x - maxX);
            int dz = z < minZ ? minZ - z : Math.Max(0, z - maxZ);
            return (Math.Max(dx, dz) + Math.Min(dx, dz) * 0.41421356f) * grid.CellSize;
        }
        int start = sz * grid.Width + sx;
        ResourceSearchWorkspace.SearchJob? job = null;
        if (workspace is not null)
        {
            var signature = goals.Select(g => new ResourceSearchWorkspace.SearchGoal(g.Key,g.Value.Node.ResourceId,g.Value.Point,g.Value.FinalLeg)).ToArray();
            if (!workspace.TrySearch(worker.UnitId,start,pad,signature,out job))
            { status = ResourceSearchStatus.Deferred; return null; }
            maxVisits = Math.Min(maxVisits,searchSlice);
        }
        var scratch = job?.Buffer ?? new ResourceSearchWorkspace.SearchBuffer();
        var open = scratch.Open;
        if (job is null || !job.Initialized)
        {
            scratch.Begin(grid.Width * grid.Depth);
            scratch.Visit(start, 0);
            open.Enqueue(start, (Heuristic(sx, sz), 0, start));
            if (job is not null) job.Initialized = true;
        }
        ResourceNodeState? best = null;
        float bestCost = float.PositiveInfinity;
        SimVec3 bestPoint = approach;
        // Crowding/preference can change while a search waits. Re-score all
        // reached goals using this call's penalties and current resource state.
        if (job is not null)
            foreach (var reached in job.Reached)
                if (goals.TryGetValue(reached.Key,out var goal))
                {
                    float score = reached.Value + goal.FinalLeg + (penalty?.Invoke(goal.Point) ?? 0);
                    if (score < bestCost)
                    { bestCost = score; best = goal.Node; bestPoint = goal.Point; }
                }
        while (open.TryDequeue(out int current, out var priority))
        {
            if (priority.Cost > scratch.Cost(current)) continue;
            if (best is not null && priority.Estimate >= bestCost) break;
            if (visits >= maxVisits)
            {
                // This cell was popped but not expanded; retain it for the
                // next slice so no branches are lost at a budget boundary.
                if (job is not null) open.Enqueue(current,priority);
                status = ResourceSearchStatus.Deferred;
                return null;
            }
            visits++;
            int cx = current % grid.Width, cz = current / grid.Width;
            if (goals.TryGetValue(current, out var goal))
            {
                if (job is not null) job.Reached[current] = priority.Cost;
                var point = goal.Point;
                float score = priority.Cost + goal.FinalLeg + (penalty?.Invoke(point) ?? 0);
                if (score < bestCost)
                {
                    bestCost = score;
                    best = goal.Node;
                    bestPoint = point;
                }
                if (score <= priority.Cost) break;
            }
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int x = cx + dx, z = cz + dz;
                    if (!grid.IsCellClear(x, z, pad)) continue;
                    if (dx != 0 && dz != 0 && (!grid.IsCellClear(cx + dx, cz, pad) || !grid.IsCellClear(cx, cz + dz, pad))) continue;
                    int next = z * grid.Width + x;
                    float cost = priority.Cost + grid.CellSize * (dx == 0 || dz == 0 ? 1 : 1.41421356f);
                    if (scratch.Cost(next) <= cost) continue;
                    scratch.Visit(next, cost);
                    open.Enqueue(next, (cost + Heuristic(x, z), cost, next));
                }
        }
        if (best is not null)
        {
            status = ResourceSearchStatus.Found;
            approach = bestPoint;
        }
        workspace?.FinishSearch(worker.UnitId);
        return best;
    }

    private static IEnumerable<ResourceApproach?> BuildApproaches(WalkabilityGrid grid, ResourceNodeState node,
        int pad, float range, bool final)
    {
        float workRadius = range - Math.Min(0.15f, range * 0.25f);
        // Short-range camps can have no clearance-safe cell centers inside
        // their work radius, especially at fractional map coordinates.
        // Search to a clear staging cell, then use the same <=2-cell precise
        // final approach supported by the movement planner. Never relax the
        // clearance of the main route or enlarge the gameplay work radius.
        float finalReach = final ? grid.CellSize * 2f : 0;
        float goalRadius = workRadius + finalReach;
        int x0 = Math.Max(0, (int)MathF.Floor((node.Position.X - node.FootprintX * 0.5f - goalRadius - grid.OriginX) / grid.CellSize));
        int x1 = Math.Min(grid.Width - 1, (int)MathF.Ceiling((node.Position.X + node.FootprintX * 0.5f + goalRadius - grid.OriginX) / grid.CellSize));
        int z0 = Math.Max(0, (int)MathF.Floor((node.Position.Z - node.FootprintZ * 0.5f - goalRadius - grid.OriginZ) / grid.CellSize));
        int z1 = Math.Min(grid.Depth - 1, (int)MathF.Ceiling((node.Position.Z + node.FootprintZ * 0.5f + goalRadius - grid.OriginZ) / grid.CellSize));
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                if (!grid.IsCellClear(x, z, pad)) { yield return null; continue; }
                var staging = grid.CellCenter(x, z);
                float distance = ResourceSystem.DistanceToFootprint(staging, node.Position, node.FootprintX, node.FootprintZ);
                if (distance > goalRadius) { yield return null; continue; }
                var point = staging;
                if (distance > workRadius)
                {
                    if (finalReach == 0) { yield return null; continue; }
                    float tx = Math.Clamp(staging.X, node.Position.X - node.FootprintX * 0.5f, node.Position.X + node.FootprintX * 0.5f);
                    float tz = Math.Clamp(staging.Z, node.Position.Z - node.FootprintZ * 0.5f, node.Position.Z + node.FootprintZ * 0.5f);
                    point = new SimVec3(tx + (staging.X - tx) * workRadius / distance, staging.Y,
                        tz + (staging.Z - tz) * workRadius / distance);
                    point = point with { Y = grid.SampleHeight(point) };
                    if (!FinalApproachClear(grid, staging, point)) { yield return null; continue; }
                }
                if (!CanInteract(grid, point, node.Position, node.FootprintX, node.FootprintZ)) { yield return null; continue; }
                yield return new ResourceApproach(z * grid.Width + x, point, SimVec3.DistanceXZ(staging, point));
            }
    }

    private static bool FinalApproachClear(WalkabilityGrid grid, SimVec3 from, SimVec3 to)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(SimVec3.DistanceXZ(from, to) / (grid.CellSize * 0.5f)));
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            if (!grid.IsWalkable(from + (to - from) * t)) return false;
        }
        return true;
    }

    public static bool CanInteract(WalkabilityGrid grid, SimVec3 from, SimVec3 center, float sizeX, float sizeZ)
    {
        // The target's carved cells are allowed; intervening blocked cells are not.
        float tx = Math.Clamp(from.X, center.X - sizeX * 0.5f, center.X + sizeX * 0.5f);
        float tz = Math.Clamp(from.Z, center.Z - sizeZ * 0.5f, center.Z + sizeZ * 0.5f);
        float distance = MathF.Sqrt((tx - from.X) * (tx - from.X) + (tz - from.Z) * (tz - from.Z));
        int steps = Math.Max(1, (int)MathF.Ceiling(distance / (grid.CellSize * 0.5f)));
        int minX = (int)MathF.Floor((center.X - WalkabilityGrid.ResourceHalf(sizeX) - grid.OriginX) / grid.CellSize);
        int maxX = (int)MathF.Floor((center.X + WalkabilityGrid.ResourceHalf(sizeX) - grid.OriginX) / grid.CellSize);
        int minZ = (int)MathF.Floor((center.Z - WalkabilityGrid.ResourceHalf(sizeZ) - grid.OriginZ) / grid.CellSize);
        int maxZ = (int)MathF.Floor((center.Z + WalkabilityGrid.ResourceHalf(sizeZ) - grid.OriginZ) / grid.CellSize);
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            if (!grid.TryCell(from.X + (tx - from.X) * t, from.Z + (tz - from.Z) * t, out int x, out int z)) return false;
            if (x >= minX && x <= maxX && z >= minZ && z <= maxZ) return true;
            if (!grid.IsCellWalkable(x, z)) return false;
        }
        return true;
    }
}
