using System.Runtime.CompilerServices;

namespace DeChe.Core.Map;

// Canonical rendered surface: one bounded height field shared by movement,
// physics and presentation. PlaneMesh/HeightMapShape split each cell on x+z=1.
public sealed class TerrainSurface
{
    private static readonly ConditionalWeakTable<MapTerrain, TerrainSurface> Cache = new();
    public static TerrainSurface For(MapTerrain terrain) => Cache.GetValue(terrain, static t => new TerrainSurface(t));
    public int Side { get; }
    public float SizeX { get; }
    public float SizeZ { get; }
    public float[] Heights { get; }

    private TerrainSurface(MapTerrain terrain)
    {
        Side = Math.Clamp(Math.Max(terrain.SizeX, terrain.SizeZ) + 1, 65, 513);
        SizeX = terrain.SizeX;
        SizeZ = terrain.SizeZ;
        Heights = new float[Side * Side];
        for (int z = 0; z < Side; z++)
            for (int x = 0; x < Side; x++)
            {
                float wx = ((float)x / (Side - 1) - 0.5f) * SizeX;
                float wz = ((float)z / (Side - 1) - 0.5f) * SizeZ;
                // Water depth controls walkability separately. Units and the
                // picking collider stand on the surface actually drawn on screen.
                Heights[z * Side + x] = Math.Max(-0.05f, terrain.Height(wx, wz));
            }
    }

    public float Sample(float x, float z)
    {
        float px = Math.Clamp((x / SizeX + 0.5f) * (Side - 1), 0, Side - 1);
        float pz = Math.Clamp((z / SizeZ + 0.5f) * (Side - 1), 0, Side - 1);
        int ix = Math.Min((int)px, Side - 2), iz = Math.Min((int)pz, Side - 2);
        float u = px - ix, v = pz - iz;
        int i = iz * Side + ix;
        float a = Heights[i], b = Heights[i + 1], c = Heights[i + Side], d = Heights[i + Side + 1];
        return u + v <= 1f ? a + (b - a) * u + (c - a) * v
            : d + (c - d) * (1f - u) + (b - d) * (1f - v);
    }
}
