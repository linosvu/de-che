using DeChe.Core.Models;

namespace DeChe.Core.Map;

// Resolve conflicts in the channel geometry, before it becomes a height field.
// Never cut holes in the water mask to protect a starting town.
internal static class RiverChannelRouter
{
    public static RiverPoint[] Route(RiverPoint[] course, SimVec3[] bases, int sizeX, int sizeZ)
        => TryRoute(course, bases, sizeX, sizeZ, 55f) ?? TryRoute(course, bases, sizeX, sizeZ, 22f) ?? course;

    private static RiverPoint[]? TryRoute(RiverPoint[] course, SimVec3[] bases, int sizeX, int sizeZ, float dryRadius)
    {
        if (bases.Length == 0) return course;
        float width = course.Max(p => p.Width);
        float clearance = width * 0.5f + dryRadius;
        bool Clear(RiverPoint a, RiverPoint b) => bases.All(p => SegmentDistance(p.X, p.Z, a, b) >= clearance);
        if (Enumerable.Range(1, course.Length - 1).All(i => Clear(course[i - 1], course[i]))) return course;

        const int side = 129;
        float extentX = sizeX * 0.9f, extentZ = sizeZ * 0.9f;
        float stepX = extentX * 2 / (side - 1), stepZ = extentZ * 2 / (side - 1);
        RiverPoint Point(int index) => new(index % side * stepX - extentX, index / side * stepZ - extentZ, width);
        int Index(RiverPoint p) => Math.Clamp((int)MathF.Round((p.Z + extentZ) / stepZ), 0, side - 1) * side
            + Math.Clamp((int)MathF.Round((p.X + extentX) / stepX), 0, side - 1);
        int start = Index(course[0]), end = Index(course[^1]);
        var costs = Enumerable.Repeat(float.PositiveInfinity, side * side).ToArray();
        var parents = Enumerable.Repeat(-1, side * side).ToArray();
        var closed = new bool[side * side];
        var allowed = new bool[side * side];
        var attraction = new float[side * side];
        for (int i = 0; i < allowed.Length; i++)
        {
            var p = Point(i);
            float baseDistance = bases.Min(b => Distance(p.X - b.X, p.Z - b.Z));
            allowed[i] = baseDistance >= clearance;
            float originalDistance = float.MaxValue;
            for (int k = 1; k < course.Length; k++)
                originalDistance = Math.Min(originalDistance, SegmentDistance(p.X, p.Z, course[k - 1], course[k]));
            // Prefer the seeded bends and a broad dry opening where space allows.
            attraction[i] = 1f + originalDistance / Math.Min(sizeX, sizeZ) * 8f
                + Math.Max(0, clearance + 28f - baseDistance) / 28f * 2f;
        }
        if (!allowed[start] || !allowed[end] || !Clear(course[0], Point(start)) || !Clear(Point(end), course[^1])) return null;
        var queue = new PriorityQueue<int, (float Cost, int Order)>();
        costs[start] = 0;
        int order = 0;
        queue.Enqueue(start, (0, order++));
        var goal = Point(end);
        while (queue.TryDequeue(out int current, out _))
        {
            if (closed[current]) continue;
            if (current == end) break;
            closed[current] = true;
            int cx = current % side, cz = current / side;
            var a = Point(current);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || x >= side || z < 0 || z >= side) continue;
                    int next = z * side + x;
                    if (closed[next] || !allowed[next]) continue;
                    var b = Point(next);
                    if (!Clear(a, b)) continue;
                    float cost = costs[current] + Distance(b.X - a.X, b.Z - a.Z) * (attraction[current] + attraction[next]) * 0.5f;
                    if (cost >= costs[next]) continue;
                    costs[next] = cost;
                    parents[next] = current;
                    queue.Enqueue(next, (cost + Distance(goal.X - b.X, goal.Z - b.Z), order++));
                }
        }
        // An impossible layout is rejected by map validation, never hidden by a dry mask.
        if (parents[end] < 0) return null;
        var route = new List<RiverPoint> { course[^1] };
        for (int i = end; i >= 0; i = parents[i]) route.Add(Point(i));
        route.Add(course[0]);
        route.Reverse();
        var simplified = new List<RiverPoint> { course[0] };
        float tolerance = Math.Max(stepX, stepZ) * 1.2f;
        for (int from = 0; from < route.Count - 1;)
        {
            int to = from + 1;
            for (int candidate = from + 2; candidate < route.Count; candidate++)
            {
                if (!Clear(route[from], route[candidate])) break;
                bool followsRoute = true;
                for (int k = from + 1; k < candidate && followsRoute; k++)
                    followsRoute = SegmentDistance(route[k].X, route[k].Z, route[from], route[candidate]) <= tolerance;
                if (!followsRoute) break;
                to = candidate;
            }
            var p = route[to];
            // Retain local width variation from the nearest part of the seeded course.
            float best = float.MaxValue, localWidth = width;
            for (int k = 1; k < course.Length; k++)
            {
                var a = course[k - 1]; var b = course[k];
                float t = Projection(p.X, p.Z, a, b);
                float d = Distance(p.X - a.X - (b.X - a.X) * t, p.Z - a.Z - (b.Z - a.Z) * t);
                if (d < best) { best = d; localWidth = a.Width + (b.Width - a.Width) * t; }
            }
            simplified.Add(p with { Width = localWidth });
            from = to;
        }
        bool entersMap = Enumerable.Range(1, simplified.Count - 1).Any(i =>
            SegmentDistance(0, 0, simplified[i - 1], simplified[i]) <= Math.Min(sizeX, sizeZ) * 0.35f);
        return simplified.Count <= 512 && entersMap ? simplified.ToArray() : null;
    }

    private static float Projection(float x, float z, RiverPoint a, RiverPoint b)
    {
        float dx = b.X - a.X, dz = b.Z - a.Z, length = dx * dx + dz * dz;
        return length < 0.0001f ? 0 : Math.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / length, 0, 1);
    }
    private static float SegmentDistance(float x, float z, RiverPoint a, RiverPoint b)
    {
        float t = Projection(x, z, a, b);
        return Distance(x - a.X - (b.X - a.X) * t, z - a.Z - (b.Z - a.Z) * t);
    }
    private static float Distance(float x, float z) => MathF.Sqrt(x * x + z * z);
}
