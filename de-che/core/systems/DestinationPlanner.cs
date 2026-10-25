using DeChe.Core.Models;

namespace DeChe.Core.Systems;

// game-core Req 3.5: mỗi unit của một lệnh nhóm nhận một điểm đích riêng trong bán kính 4 wu quanh điểm click.
public static class DestinationPlanner
{
    public const float MaxRadius = 4.0f;

    // Slot xếp theo lưới tam giác (dày nhất trên mặt phẳng), ưu tiên slot gần tâm.
    // Unit được ghép với slot gần vị trí tương đối của nó trong nhóm, để nhóm giữ hình và ít cắt nhau.
    // Unit không còn slot trống giữ nguyên đích gốc.
    public static SimVec3[] Assign(IReadOnlyList<SimVec3> unitPositions, SimVec3 destination, float spacing,
        Func<SimVec3, bool> isFree, float maxRadius = MaxRadius)
    {
        int n = unitPositions.Count;
        var result = new SimVec3[n];
        Array.Fill(result, destination);
        if (n <= 1)
            return result;

        var slots = Slots(destination, spacing, maxRadius).Where(isFree).Take(n).ToList();
        if (slots.Count == 0)
            return result;

        float cx = 0f, cz = 0f;
        foreach (var p in unitPositions)
        {
            cx += p.X;
            cz += p.Z;
        }
        cx /= n;
        cz /= n;

        var pairs = new List<(float Cost, int Unit, int Slot)>(n * slots.Count);
        for (int u = 0; u < n; u++)
        {
            float rx = unitPositions[u].X - cx, rz = unitPositions[u].Z - cz;
            for (int s = 0; s < slots.Count; s++)
            {
                float dx = slots[s].X - destination.X - rx, dz = slots[s].Z - destination.Z - rz;
                pairs.Add((dx * dx + dz * dz, u, s));
            }
        }
        pairs.Sort();

        var unitDone = new bool[n];
        var slotDone = new bool[slots.Count];
        foreach (var (_, u, s) in pairs)
        {
            if (unitDone[u] || slotDone[s])
                continue;
            result[u] = slots[s];
            unitDone[u] = slotDone[s] = true;
        }
        return result;
    }

    public static IEnumerable<SimVec3> Slots(SimVec3 center, float spacing, float maxRadius = MaxRadius)
    {
        float rowStep = spacing * 0.8660254f;
        int rows = (int)(maxRadius / rowStep);
        int cols = (int)(maxRadius / spacing) + 1;
        var slots = new List<(float Dist, SimVec3 Pos)>();
        for (int j = -rows; j <= rows; j++)
        {
            float shift = (j & 1) == 0 ? 0f : spacing * 0.5f;
            for (int i = -cols; i <= cols; i++)
            {
                float x = i * spacing + shift, z = j * rowStep;
                float d = MathF.Sqrt(x * x + z * z);
                if (d <= maxRadius + 1e-4f)
                    slots.Add((d, new SimVec3(center.X + x, center.Y, center.Z + z)));
            }
        }
        return slots
            .OrderBy(s => s.Dist)
            .ThenBy(s => s.Pos.X)
            .ThenBy(s => s.Pos.Z)
            .Select(s => s.Pos);
    }
}
