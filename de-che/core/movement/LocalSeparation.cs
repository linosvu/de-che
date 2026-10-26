using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Movement;

// Va chạm mềm trong một tick: các unit đang di chuyển đẩy nhau và đẩy unit đứng yên.
// Unit HoldPosition không bao giờ bị đẩy. Mọi vị trí mới phải đi được.
public static class LocalSeparation
{
    public const float NarrowScale = 0.6f;
    private const float Skin = 0.05f;
    private const int Passes = 2;

    public readonly record struct Body(int Id, SimVec3 Position, SimVec3 Forward, float Radius, bool Moving, bool Pushable, bool Narrow, bool Crowded);

    public static Dictionary<int, SimVec3> Resolve(IReadOnlyList<Body> bodies, Func<SimVec3, bool> walkable)
    {
        var positions = bodies.ToDictionary(b => b.Id, b => b.Position);
        var grid = new SpatialHashGrid(2f);
        var neighbors = new List<int>();

        for (int pass = 0; pass < Passes; pass++)
        {
            grid.Clear();
            foreach (var body in bodies)
                grid.Insert(body.Id, positions[body.Id]);

            foreach (var body in bodies.OrderBy(b => b.Id))
            {
                if (!body.Moving)
                    continue;
                var pos = positions[body.Id];
                grid.QueryRadius(pos, body.Radius * 4f, neighbors);
                foreach (int otherId in neighbors)
                {
                    if (otherId == body.Id)
                        continue;
                    var other = bodies.First(b => b.Id == otherId);
                    float needed = ContactDistance(body, other);
                    var away = positions[otherId] - pos;
                    float dist = away.LengthXZ();
                    if (dist >= needed)
                        continue;
                    float overlap = needed - dist;
                    float nx, nz;
                    if (dist > 1e-4f)
                    {
                        nx = away.X / dist;
                        nz = away.Z / dist;
                    }
                    else
                    {
                        float angle = (body.Id * 2 + otherId) * 0.78539816f;
                        nx = MathF.Cos(angle);
                        nz = MathF.Sin(angle);
                    }

                    bool otherMoves = other.Moving;
                    // Chỉ đẩy unit đứng yên khi nó chắn đúng phía trước và unit đi đã kẹt.
                    float ahead = dist > 1e-4f ? (nx * body.Forward.X + nz * body.Forward.Z) : 1f;
                    bool push = other.Pushable && body.Crowded && ahead > 0.5f;
                    if (otherMoves && body.Id < otherId)
                        TryMove(positions, otherId, nx * overlap * 0.5f, nz * overlap * 0.5f, walkable);
                    else if (push)
                        TryMove(positions, otherId, nx * overlap, nz * overlap, walkable);
                    if (otherMoves && body.Id < otherId)
                        Nudge(positions, body, -nx * overlap * 0.5f, -nz * overlap * 0.5f, walkable);
                    else if (!other.Pushable || !push)
                        Nudge(positions, body, -nx * overlap, -nz * overlap, walkable);
                    pos = positions[body.Id];
                }
            }
        }
        return positions;
    }

    private static float ContactDistance(Body a, Body b)
    {
        float scale = a.Narrow && b.Narrow ? NarrowScale : 1f;
        return (a.Radius + b.Radius) * scale - Skin;
    }

    // Unit đang đi chỉ được nhích sang ngang, không bị kéo ngược hướng di chuyển.
    private static void Nudge(Dictionary<int, SimVec3> positions, Body body, float dx, float dz, Func<SimVec3, bool> walkable)
    {
        float along = dx * body.Forward.X + dz * body.Forward.Z;
        if (along < 0f)
        {
            dx -= body.Forward.X * along;
            dz -= body.Forward.Z * along;
        }
        TryMove(positions, body.Id, dx, dz, walkable);
    }

    // Trượt dọc biên: nếu cả bước đụng vật cản thì thử từng trục, để unit không bị dính vào mép.
    private static void TryMove(Dictionary<int, SimVec3> positions, int id, float dx, float dz, Func<SimVec3, bool> walkable)
    {
        var current = positions[id];
        foreach (var (sx, sz) in new[] { (dx, dz), (dx, 0f), (0f, dz) })
        {
            var next = current with { X = current.X + sx, Z = current.Z + sz };
            if (MathF.Abs(sx) + MathF.Abs(sz) > 1e-5f && walkable(next))
            {
                positions[id] = next;
                return;
            }
        }
    }
}
