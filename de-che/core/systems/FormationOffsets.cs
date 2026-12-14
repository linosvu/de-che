using DeChe.Core.Models;

namespace DeChe.Core.Systems;

/// <summary>Offset đội hình Line/Box/Scatter/Custom theo RankWidth.</summary>
public static class FormationOffsets
{
    public static SimVec3[] Compute(FormationType formation, int count, float spacing, int rankWidth = 0)
    {
        if (count <= 0)
            return Array.Empty<SimVec3>();
        return formation switch
        {
            FormationType.Line => Line(count, spacing),
            FormationType.Scatter => Scatter(count, spacing),
            FormationType.Custom => Box(count, spacing, rankWidth > 0 ? rankWidth : Cols(count)),
            _ => Box(count, spacing, rankWidth > 0 ? rankWidth : Cols(count)),
        };
    }

    public static int Widen(int rankWidth, int count) => Math.Min(count, Math.Max(1, rankWidth + 1));
    public static int Narrow(int rankWidth, int count) => Math.Max(1, Math.Min(rankWidth <= 0 ? Cols(count) : rankWidth, count) - 1);

    private static int Cols(int n) => Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(n)));

    private static SimVec3[] Line(int count, float spacing)
    {
        var result = new SimVec3[count];
        float start = -(count - 1) * spacing * 0.5f;
        for (int i = 0; i < count; i++)
            result[i] = new SimVec3(start + i * spacing, 0f, 0f);
        return result;
    }

    private static SimVec3[] Box(int count, float spacing, int cols)
    {
        cols = Math.Clamp(cols, 1, count);
        int rows = (int)MathF.Ceiling(count / (float)cols);
        var result = new SimVec3[count];
        float originX = -(cols - 1) * spacing * 0.5f;
        float originZ = -(rows - 1) * spacing * 0.5f;
        for (int i = 0; i < count; i++)
        {
            int c = i % cols, r = i / cols;
            result[i] = new SimVec3(originX + c * spacing, 0f, originZ + r * spacing);
        }
        return result;
    }

    private static SimVec3[] Scatter(int count, float spacing)
    {
        var result = new SimVec3[count];
        // Deterministic pseudo-scatter from index (no RNG).
        float ring = spacing;
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.399963f; // golden angle
            float r = ring * MathF.Sqrt(i + 1);
            result[i] = new SimVec3(MathF.Cos(angle) * r, 0f, MathF.Sin(angle) * r);
        }
        return result;
    }
}
