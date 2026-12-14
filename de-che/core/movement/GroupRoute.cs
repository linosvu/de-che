using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Movement;

// Tuyến dùng chung của cả nhóm: một polyline, chiều dài cung tích lũy và profile khoảng trống
// hai bên. Làn của từng unit trượt và co vào khoảng trống đó thay vì mỗi unit tự tìm đường.
public sealed class GroupRoute
{
    public const float SampleStep = 0.5f;
    public const float MaxClearance = 4f;
    private const float SmoothWindow = 1.5f;

    private readonly SimVec3[] _points;
    private readonly float[] _cumulative;
    private readonly float[] _left;
    private readonly float[] _right;

    private GroupRoute(SimVec3[] points, float[] cumulative, float[] left, float[] right)
    {
        _points = points;
        _cumulative = cumulative;
        _left = left;
        _right = right;
    }

    public float Length => _cumulative[^1];

    public static GroupRoute Build(SimVec3[] path, IPathService paths, float radius, bool profileClearance = true)
    {
        var points = path.Length == 0 ? new[] { SimVec3.Zero } : path;
        if (points.Length == 1)
            points = new[] { points[0], points[0] };
        var cumulative = new float[points.Length];
        for (int i = 1; i < points.Length; i++)
            cumulative[i] = cumulative[i - 1] + SimVec3.DistanceXZ(points[i - 1], points[i]);

        int samples = Math.Max(1, (int)MathF.Ceiling(cumulative[^1] / SampleStep) + 1);
        var left = new float[samples];
        var right = new float[samples];
        if (profileClearance)
        {
            for (int i = 0; i < samples; i++)
            {
                float s = Math.Min(cumulative[^1], i * SampleStep);
                FrameAt(points, cumulative, s, out var origin, out var tangent, out var normal);
                left[i] = Probe(paths, origin, normal, radius);
                right[i] = Probe(paths, origin, new SimVec3(-normal.X, 0f, -normal.Z), radius);
            }
            Smooth(left);
            Smooth(right);
        }
        else
        {
            Array.Fill(left, MaxClearance);
            Array.Fill(right, MaxClearance);
        }
        return new GroupRoute(points, cumulative, left, right);
    }

    // Đặt dải làn [min, max] vào khoảng trống tại s: co khi hẹp, trượt sang phía thoáng khi lệch.
    public (float Min, float Max) Fit(float s, float min, float max, float margin)
    {
        Clearance(s, out float left, out float right);
        float lo = -(right - margin);
        float hi = left - margin;
        if (hi - lo < 0.05f)
        {
            float mid = (lo + hi) * 0.5f;
            return (mid, mid);
        }
        float width = Math.Min(Math.Max(0f, max - min), hi - lo);
        float upper = hi - width;
        if (upper < lo)
            upper = lo;
        float start = Math.Clamp(min, lo, upper);
        return (start, start + width);
    }

    public SimVec3 PointAt(float s, float lateral)
    {
        FrameAt(_points, _cumulative, Math.Clamp(s, 0f, Length), out var origin, out _, out var normal);
        return new SimVec3(origin.X + normal.X * lateral, origin.Y, origin.Z + normal.Z * lateral);
    }

    public float Project(SimVec3 position)
    {
        float best = 0f;
        float bestDist = float.MaxValue;
        for (int i = 1; i < _points.Length; i++)
        {
            var a = _points[i - 1];
            var b = _points[i];
            float len = _cumulative[i] - _cumulative[i - 1];
            float t = len < 1e-4f ? 0f : Math.Clamp(((position.X - a.X) * (b.X - a.X) + (position.Z - a.Z) * (b.Z - a.Z)) / (len * len), 0f, 1f);
            float dx = position.X - (a.X + (b.X - a.X) * t);
            float dz = position.Z - (a.Z + (b.Z - a.Z) * t);
            float dist = dx * dx + dz * dz;
            if (dist < bestDist)
            {
                bestDist = dist;
                best = _cumulative[i - 1] + t * len;
            }
        }
        return best;
    }

    // Hướng đoạn cuối có độ dài; tuyến suy biến thành một điểm thì trả vector 0.
    public SimVec3 EndDirection()
    {
        for (int i = _points.Length - 1; i > 0; i--)
        {
            float len = _cumulative[i] - _cumulative[i - 1];
            if (len > 1e-3f)
                return new SimVec3((_points[i].X - _points[i - 1].X) / len, 0f, (_points[i].Z - _points[i - 1].Z) / len);
        }
        return SimVec3.Zero;
    }

    // Độ dài cung của đỉnh đầu tiên sau s và đỉnh cuối cùng không quá s.
    public float VertexAfter(float s)
    {
        foreach (float c in _cumulative)
            if (c > s + 1e-3f)
                return c;
        return Length;
    }

    public float VertexBefore(float s)
    {
        float best = 0f;
        foreach (float c in _cumulative)
            if (c <= s + 1e-3f)
                best = c;
        return best;
    }

    public int RemainingStart(float s)
    {
        for (int i = 0; i < _points.Length; i++)
            if (_cumulative[i] >= s - 1e-3f) return i;
        return _points.Length;
    }

    public SimVec3[] Remaining(float s, SimVec3 final)
    {
        var points = new List<SimVec3>();
        for (int i = 0; i < _points.Length; i++)
            if (_cumulative[i] >= s - 1e-3f)
                points.Add(_points[i]);
        if (points.Count == 0 || SimVec3.DistanceXZ(points[^1], final) > 0.05f)
            points.Add(final);
        return points.ToArray();
    }

    private void Clearance(float s, out float left, out float right)
    {
        if (_left.Length == 1)
        {
            left = _left[0];
            right = _right[0];
            return;
        }
        float f = Math.Clamp(s / SampleStep, 0f, _left.Length - 1);
        int i = (int)f;
        int j = Math.Min(i + 1, _left.Length - 1);
        float t = f - i;
        left = _left[i] + (_left[j] - _left[i]) * t;
        right = _right[i] + (_right[j] - _right[i]) * t;
    }

    // Khoảng trống liền mạch tính từ tuyến; dừng ở mẫu đầu tiên bị chặn.
    private static float Probe(IPathService paths, SimVec3 origin, SimVec3 normal, float radius)
    {
        float clear = 0f;
        for (float d = SampleStep; d <= MaxClearance + 1e-3f; d += SampleStep)
        {
            var p = new SimVec3(origin.X + normal.X * (d + radius), origin.Y, origin.Z + normal.Z * (d + radius));
            if (!paths.IsWalkable(p))
                break;
            clear = d;
        }
        return clear;
    }

    // Nhìn trước SmoothWindow để làn co dần trước chỗ hẹp, không bị mép vật cản phía sau kéo thấp.
    private static void Smooth(float[] values)
    {
        int window = Math.Max(1, (int)MathF.Round(SmoothWindow / SampleStep));
        var copy = (float[])values.Clone();
        for (int i = 0; i < values.Length; i++)
        {
            float worst = float.MaxValue;
            for (int k = i; k <= Math.Min(values.Length - 1, i + window); k++)
                worst = Math.Min(worst, copy[k]);
            values[i] = worst;
        }
    }

    private static void FrameAt(SimVec3[] points, float[] cumulative, float s, out SimVec3 origin, out SimVec3 tangent, out SimVec3 normal)
    {
        int seg = 1;
        while (seg < cumulative.Length - 1 && cumulative[seg] < s)
            seg++;
        var a = points[seg - 1];
        var b = points[seg];
        float len = Math.Max(1e-4f, cumulative[seg] - cumulative[seg - 1]);
        float t = Math.Clamp((s - cumulative[seg - 1]) / len, 0f, 1f);
        origin = new SimVec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        tangent = new SimVec3((b.X - a.X) / len, 0f, (b.Z - a.Z) / len);
        normal = new SimVec3(-tangent.Z, 0f, tangent.X);
    }
}
