using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Map;

public sealed record RiverPoint(float X, float Z, float Width);
public sealed record MapRiver
{
    public RiverPoint[] Points { get; init; } = [];
    public bool Shallow { get; init; }
    public bool ProtectBases { get; init; }
}

public readonly record struct RiverSample(float Distance, bool Shallow);

// The same deterministic surface drives navigation, placement, rendering and saves.
public sealed record MapTerrain
{
    private static readonly (float X, float Z)[] Hills = [(-0.23f, 0.08f), (0.23f, -0.08f), (-0.12f, -0.28f), (0.12f, 0.28f)];
    public string Style { get; init; } = "rivers";
    public int Seed { get; init; } = 7;
    public int SizeX { get; init; } = 512;
    public int SizeZ { get; init; } = 512;
    public SimVec3[] Bases { get; init; } = [];
    // Null retains the original river formula so existing save checksums and
    // navigation stay intact. New maps store their editable river paths.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MapRiver[]? Rivers { get; init; }
    public bool HasRiver => Rivers is null ? Style == "rivers" : Rivers.Any(r => !r.Shallow && r.Points.Length > 1);
    public float RiverHalfWidth => Math.Clamp(Math.Min(SizeX, SizeZ) * 0.018f, 5f, 14f);
    public float FordHalfWidth => Math.Clamp(Math.Min(SizeX, SizeZ) * 0.024f, 7f, 18f);
    public float Phase => (Seed % 997) * 0.013f;
    public float RiverCenter(float z) => Math.Min(SizeX, SizeZ) * 0.055f *
        (0.7f * MathF.Sin(z / SizeZ * MathF.Tau * 1.4f + Phase) + 0.3f * MathF.Sin(z / SizeZ * MathF.Tau * 3f - Phase));
    public float FordDistance(float z) => Math.Min(MathF.Abs(z), Math.Min(MathF.Abs(z - SizeZ * 0.29f), MathF.Abs(z + SizeZ * 0.29f)));

    // Bases and their opening resources stay on broad, flat, dry land.
    private float BaseBlend(float x, float z)
    {
        float blend = 1f;
        foreach (var start in Bases)
        {
            float dx = x - start.X, dz = z - start.Z;
            blend = Math.Min(blend, Smooth(48f, 62f, MathF.Sqrt(dx * dx + dz * dz)));
        }
        return blend;
    }

    public float RiverDistance(float x, float z) => MathF.Abs(x - RiverCenter(z));
    public RiverSample RiverAt(float x, float z)
    {
        if (Rivers is null)
            return new RiverSample(HasRiver && BaseBlend(x, z) > 0.5f ? RiverDistance(x, z) - RiverHalfWidth : float.MaxValue,
                HasRiver && FordDistance(z) <= FordHalfWidth);
        float distance = float.MaxValue;
        bool shallow = false;
        float blend = -1f;
        foreach (var river in Rivers)
        {
            if (river.ProtectBases && (blend < 0 ? blend = BaseBlend(x, z) : blend) <= 0.5f) continue;
            float d = DistanceToRiver(river, x, z);
            if (river.Shallow) shallow |= d <= 0;
            else distance = Math.Min(distance, d);
        }
        return new RiverSample(distance, shallow);
    }

    public static float DistanceToRiver(MapRiver river, float x, float z)
    {
        float best = float.MaxValue;
        for (int i = 1; i < river.Points.Length; i++)
        {
            var a = river.Points[i - 1];
            var b = river.Points[i];
            float dx = b.X - a.X, dz = b.Z - a.Z;
            float length2 = dx * dx + dz * dz;
            float t = length2 < 0.0001f ? 0 : Math.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / length2, 0, 1);
            float px = x - a.X - t * dx, pz = z - a.Z - t * dz;
            float width = a.Width + (b.Width - a.Width) * t;
            best = Math.Min(best, MathF.Sqrt(px * px + pz * pz) - width * 0.5f);
        }
        return best;
    }

    public bool IsWater(float x, float z) => RiverAt(x, z).Distance < 0;
    public bool IsDeepWater(float x, float z) { var sample = RiverAt(x, z); return sample.Distance < 0 && !sample.Shallow; }
    public bool IsCrossing(float x, float z, float padding = 0f)
    {
        if (Rivers is null) return HasRiver && RiverDistance(x, z) < RiverHalfWidth + 6f + padding && FordDistance(z) < FordHalfWidth + padding;
        var sample = RiverAt(x, z);
        return sample.Distance < 6f + padding && Rivers.Any(r => r.Shallow && DistanceToRiver(r, x, z) <= padding);
    }

    public float Height(float x, float z) => Height(x, z, RiverAt(x, z));

    public float Height(float x, float z, RiverSample river)
    {
        float blend = BaseBlend(x, z);
        float hill = 0f;
        float radius = Math.Clamp(Math.Min(SizeX, SizeZ) * 0.115f, 22f, 110f);
        foreach (var (hx, hz) in Hills)
        {
            if (Style == "flat") break;
            float dx = x - hx * SizeX, dz = z - hz * SizeZ;
            float r = MathF.Sqrt(dx * dx + dz * dz) / radius;
            // Broad summit and gentle ramps; no hidden damage or speed bonuses.
            hill = Math.Max(hill, 5.5f * (1f - Smooth(0.28f, 1f, r)));
        }
        if (!HasRiver) return hill * blend;
        if (Rivers is null)
        {
            float legacyBank = Smooth(RiverHalfWidth, RiverHalfWidth + 5f, RiverDistance(x, z));
            return ((FordDistance(z) <= FordHalfWidth ? -0.12f : -1.4f) * (1f - legacyBank) + hill * legacyBank) * blend;
        }
        float bank = Smooth(0, 5f, river.Distance);
        // Walkable fords sit just below the visible water surface.
        float bed = river.Shallow ? -0.12f : -1.4f;
        // User-drawn rivers are allowed outside the automatic base clearings.
        float hillBank = Smooth(0, 20f, river.Distance);
        return bed * (1f - bank) + hill * hillBank * blend;
    }

    public bool ResourceSafe(SimVec3 p, float sizeX, float sizeZ)
    {
        float pad = Math.Max(sizeX, sizeZ) * 0.5f + 1f;
        for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                if (IsWater(p.X + x * pad, p.Z + z * pad) || IsCrossing(p.X + x * pad, p.Z + z * pad, 3f))
                    return false;
        return true;
    }

    public void Apply(WalkabilityGrid grid)
    {
        grid.Terrain = this;
        if (!HasRiver) return;
        if (Rivers is not null)
        {
            var left = Enumerable.Repeat(grid.Width, grid.Depth).ToArray();
            var right = Enumerable.Repeat(-1, grid.Depth).ToArray();
            foreach (var river in Rivers.Where(r => !r.Shallow))
                for (int i = 1; i < river.Points.Length; i++)
                {
                    var a = river.Points[i - 1]; var b = river.Points[i];
                    float pad = Math.Max(a.Width, b.Width) * 0.5f + grid.CellSize;
                    int x0 = Math.Clamp((int)MathF.Floor((Math.Min(a.X, b.X) - pad - grid.OriginX) / grid.CellSize), 0, grid.Width - 1);
                    int x1 = Math.Clamp((int)MathF.Ceiling((Math.Max(a.X, b.X) + pad - grid.OriginX) / grid.CellSize), 0, grid.Width - 1);
                    int z0 = Math.Clamp((int)MathF.Floor((Math.Min(a.Z, b.Z) - pad - grid.OriginZ) / grid.CellSize), 0, grid.Depth - 1);
                    int z1 = Math.Clamp((int)MathF.Ceiling((Math.Max(a.Z, b.Z) + pad - grid.OriginZ) / grid.CellSize), 0, grid.Depth - 1);
                    for (int z = z0; z <= z1; z++) { left[z] = Math.Min(left[z], x0); right[z] = Math.Max(right[z], x1); }
                }
            for (int z = 0; z < grid.Depth; z++)
                for (int x = left[z]; x <= right[z]; x++)
                {
                    float wx = grid.OriginX + (x + 0.5f) * grid.CellSize, wz = grid.OriginZ + (z + 0.5f) * grid.CellSize;
                    if (IsDeepWater(wx, wz)) grid.SetBlocked(wx, wz, 0, 0);
                }
            return;
        }
        // Legacy maps only scan their original ribbon.
        for (int z = 0; z < grid.Depth; z++)
        {
            float wz = grid.OriginZ + (z + 0.5f) * grid.CellSize;
            float center = RiverCenter(wz);
            int from = Math.Max(0, (int)MathF.Floor((center - RiverHalfWidth - grid.OriginX) / grid.CellSize));
            int to = Math.Min(grid.Width - 1, (int)MathF.Ceiling((center + RiverHalfWidth - grid.OriginX) / grid.CellSize));
            for (int x = from; x <= to; x++)
            {
                float wx = grid.OriginX + (x + 0.5f) * grid.CellSize;
                if (IsDeepWater(wx, wz)) grid.SetBlocked(wx, wz, 0f, 0f);
            }
        }
    }

    public static MapTerrain Generate(int seed, int sizeX, int sizeZ, SimVec3[] bases, float width = 0, float winding = 1f)
    {
        float size = Math.Min(sizeX, sizeZ);
        width = width > 0 ? width : Math.Clamp(size * 0.12f, 36f, 120f);
        var random = new Random(seed);
        float phase1 = (float)random.NextDouble() * MathF.Tau;
        float phase2 = (float)random.NextDouble() * MathF.Tau;
        float angle = ((float)random.NextDouble() - 0.5f) * 1.1f;
        if (random.Next(2) == 1) angle += MathF.PI * 0.5f;
        float sin = MathF.Sin(angle), cos = MathF.Cos(angle);
        RiverPoint Point(float along, float across, float w) => new(across * cos + along * sin, along * cos - across * sin, w);
        var points = new List<RiverPoint>();
        for (int i = 0; i <= 32; i++)
        {
            float t = (i / 32f - 0.5f) * 1.5f;
            float across = size * winding * (0.10f * MathF.Sin(t * 6.3f + phase1) + 0.045f * MathF.Sin(t * 13f + phase2));
            float w = Math.Clamp(width * (0.86f + 0.22f * MathF.Sin(t * 10f + phase2) + 0.12f * MathF.Sin(t * 21f + phase1)), 4f, 240f);
            points.Add(Point(t * size, across, w));
        }
        var routed = RiverChannelRouter.Route(points.ToArray(), bases, sizeX, sizeZ);
        var rivers = new List<MapRiver> { new() { Points = routed } };
        // Crossings follow the final channel, including any detours around towns.
        var segments = new List<(RiverPoint A, RiverPoint B, float Length)>();
        for (int i = 1; i < routed.Length; i++)
            if (ClipToInterior(routed[i - 1], routed[i], sizeX * 0.45f, sizeZ * 0.45f, out var a, out var b))
            {
                float length = SimVec3.DistanceXZ(new(a.X, 0, a.Z), new(b.X, 0, b.Z));
                if (length > 0.001f) segments.Add((a, b, length));
            }
        float total = segments.Sum(s => s.Length);
        for (int k = 0; k < 3; k++)
        {
            if (segments.Count == 0) break;
            float fraction = (k + 1) * 0.25f + (float)(random.NextDouble() - 0.5) * 0.06f;
            float remaining = total * fraction;
            int index = 0;
            for (; index < segments.Count - 1; index++)
            {
                if (remaining <= segments[index].Length) break;
                remaining -= segments[index].Length;
            }
            var (a, b, length) = segments[index];
            float t = remaining / length;
            var p = new RiverPoint(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t, a.Width + (b.Width - a.Width) * t);
            float dx = b.X - a.X, dz = b.Z - a.Z;
            float reach = p.Width * 0.85f + 12f;
            float fordWidth = Math.Clamp(size * 0.038f, 12f, 28f);
            rivers.Add(new MapRiver { Shallow = true, Points = [
                new(p.X - dz / length * reach, p.Z + dx / length * reach, fordWidth),
                new(p.X + dz / length * reach, p.Z - dx / length * reach, fordWidth)] });
        }
        return new MapTerrain { Seed = seed, SizeX = sizeX, SizeZ = sizeZ, Bases = bases, Rivers = rivers.ToArray() };
    }

    private static bool ClipToInterior(RiverPoint start, RiverPoint end, float halfX, float halfZ, out RiverPoint a, out RiverPoint b)
    {
        float low = 0, high = 1;
        bool Axis(float from, float to, float half)
        {
            float delta = to - from;
            if (MathF.Abs(delta) < 0.0001f) return MathF.Abs(from) <= half;
            float t0 = (-half - from) / delta, t1 = (half - from) / delta;
            low = Math.Max(low, Math.Min(t0, t1));
            high = Math.Min(high, Math.Max(t0, t1));
            return low <= high;
        }
        RiverPoint At(float t) => new(start.X + (end.X - start.X) * t, start.Z + (end.Z - start.Z) * t,
            start.Width + (end.Width - start.Width) * t);
        bool clipped = Axis(start.X, end.X, halfX) && Axis(start.Z, end.Z, halfZ);
        a = At(low); b = At(high);
        return clipped;
    }

    private static float Smooth(float low, float high, float value)
    {
        float t = Math.Clamp((value - low) / (high - low), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
