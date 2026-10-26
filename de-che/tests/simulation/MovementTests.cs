using CsCheck;
using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class MovementTests
{
    private const float Radius = 0.4f;

    // Một hình chữ nhật không đi được; path vẫn đi thẳng (chỉ dùng cho test fallback đích).
    private sealed class BlockedRectPathService(float minX, float maxX, float minZ, float maxZ) : IPathService
    {
        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius) => new[] { to };

        public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f)
        {
            if (IsWalkable(destination))
                return destination;
            var candidates = new[]
            {
                destination with { X = minX - 0.01f },
                destination with { X = maxX + 0.01f },
                destination with { Z = minZ - 0.01f },
                destination with { Z = maxZ + 0.01f },
            };
            return candidates.OrderBy(c => SimVec3.DistanceXZ(c, destination)).ThenBy(c => c.X).ThenBy(c => c.Z).First();
        }

        public bool IsWalkable(SimVec3 p) => p.X < minX || p.X > maxX || p.Z < minZ || p.Z > maxZ;
        public float SampleHeight(float x, float z) => 0f;
    }

    // Tường thẳng đứng. Path ngắn nhất vòng qua đầu gần hơn; mọi unit dùng chung một đỉnh góc.
    private sealed class WallPathService(float minX, float maxX, float minZ, float maxZ) : IPathService
    {
        private const float Clearance = 0.75f;

        public SimVec3[]? ComputePath(SimVec3 start, SimVec3 to, float agentRadius)
        {
            if (!SegmentHits(start, to))
                return new[] { to };
            float north = maxZ + Clearance;
            float south = minZ - Clearance;
            float east = maxX + Clearance;
            var northPath = new[] { new SimVec3(start.X, 0f, north), new SimVec3(east, 0f, north), to };
            var southPath = new[] { new SimVec3(start.X, 0f, south), new SimVec3(east, 0f, south), to };
            float northLen = MathF.Abs(start.Z - north) + MathF.Abs(to.Z - north) + MathF.Abs(to.X - start.X);
            float southLen = MathF.Abs(start.Z - south) + MathF.Abs(to.Z - south) + MathF.Abs(to.X - start.X);
            return northLen <= southLen ? northPath : southPath;
        }

        public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4f)
        {
            if (IsWalkable(destination))
                return destination;
            float toLeft = destination.X - minX;
            float toRight = maxX - destination.X;
            float toSouth = destination.Z - minZ;
            float toNorth = maxZ - destination.Z;
            if (toLeft <= toRight && toLeft <= toSouth && toLeft <= toNorth)
                return new SimVec3(minX - 0.05f, 0f, Math.Clamp(destination.Z, minZ, maxZ));
            if (toRight <= toSouth && toRight <= toNorth)
                return new SimVec3(maxX + 0.05f, 0f, Math.Clamp(destination.Z, minZ, maxZ));
            if (toSouth <= toNorth)
                return new SimVec3(Math.Clamp(destination.X, minX, maxX), 0f, minZ - 0.05f);
            return new SimVec3(Math.Clamp(destination.X, minX, maxX), 0f, maxZ + 0.05f);
        }

        public bool IsWalkable(SimVec3 p) => p.X < minX || p.X > maxX || p.Z < minZ || p.Z > maxZ;
        public float SampleHeight(float x, float z) => 0f;

        private bool SegmentHits(SimVec3 a, SimVec3 b)
        {
            int steps = Math.Max(1, (int)MathF.Ceiling(SimVec3.DistanceXZ(a, b) / 0.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                var p = new SimVec3(a.X + (b.X - a.X) * t, 0f, a.Z + (b.Z - a.Z) * t);
                if (!IsWalkable(p))
                    return true;
            }
            return false;
        }
    }

    // Giống NavigationServer3D trên đất phẳng: mặt navmesh cao 0,5 và path gồm cả điểm xuất phát.
    private sealed class RaisedNavmeshPathService : IPathService
    {
        private const float Height = 0.5f;
        public SimVec3[]? ComputePath(SimVec3 start, SimVec3 to, float agentRadius) =>
            new[] { start with { Y = Height }, to with { Y = Height } };
        public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f) => destination with { Y = Height };
        public bool IsWalkable(SimVec3 position) => true;
        public float SampleHeight(float x, float z) => Height;
    }

    private static UnitState Villager(int player, float x, float z) => new()
    {
        PlayerId = player,
        Speed = 3.5f,
        AgentRadius = Radius,
        Position = new SimVec3(x, 0f, z),
    };

    private static (WorldSimulation World, TickSystem Ticks) NewGame(IPathService? paths = null) =>
        NewGame(new WorldSimulation(paths ?? new StraightLinePathService()));

    private static (WorldSimulation World, TickSystem Ticks) NewGame(WorldSimulation world) => (world, new TickSystem(world));

    private static List<SimulationDiff> Run(TickSystem ticks, int count)
    {
        var diffs = new List<SimulationDiff>();
        for (int i = 0; i < count; i++)
        {
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
            diffs.Add(diff);
        }
        return diffs;
    }

    private static int[] SpawnGrid(WorldSimulation world, int player, int count, float x0, float z0, float spacing, int columns)
    {
        var ids = new int[count];
        for (int i = 0; i < count; i++)
            ids[i] = world.SpawnUnit(Villager(player, x0 + (i % columns) * spacing, z0 + (i / columns) * spacing));
        return ids;
    }

    [Fact]
    public void GridQueryMatchesBruteForce()
    {
        Gen.Select(Gen.Float[-50f, 50f], Gen.Float[-50f, 50f]).Array[0, 200]
            .Select(Gen.Float[-50f, 50f], Gen.Float[-50f, 50f], Gen.Float[0f, 12f])
            .Sample((points, cx, cz, radius) =>
            {
                var grid = new SpatialHashGrid(2f);
                for (int i = 0; i < points.Length; i++)
                    grid.Insert(i, new SimVec3(points[i].Item1, 0f, points[i].Item2));
                var center = new SimVec3(cx, 0f, cz);
                var results = new List<int>();
                grid.QueryRadius(center, radius, results);

                var expected = Enumerable.Range(0, points.Length)
                    .Where(i => SimVec3.DistanceXZ(new SimVec3(points[i].Item1, 0f, points[i].Item2), center) <= radius)
                    .ToList();
                Assert.Equal(expected, results);
            }, iter: 300);
    }

    // Req 3.5: mỗi unit một đích riêng trong 4 wu; không đủ slot thì giữ đích gốc.
    [Fact]
    public void GroupDestinationsAreDistinctAndWithinRadius()
    {
        Gen.Select(Gen.Float[-30f, 30f], Gen.Float[-30f, 30f]).Array[2, 60]
            .Select(Gen.Float[-20f, 20f], Gen.Float[-20f, 20f])
            .Sample((units, dx, dz) =>
            {
                var destination = new SimVec3(dx, 0f, dz);
                float spacing = 2f * Radius + 0.05f;
                var positions = units.Select(u => new SimVec3(u.Item1, 0f, u.Item2)).ToList();
                var targets = DestinationPlanner.Assign(positions, destination, spacing, _ => true);

                int slotCount = DestinationPlanner.Slots(destination, spacing).Count();
                Assert.True(slotCount >= 50, $"chỉ có {slotCount} slot trong 4 wu");
                var assigned = targets.Take(Math.Min(units.Length, slotCount)).ToList();
                foreach (var t in targets)
                    Assert.True(SimVec3.DistanceXZ(t, destination) <= DestinationPlanner.MaxRadius + 1e-3f);
                Assert.Equal(assigned.Count, assigned.Distinct().Count());
                for (int i = 0; i < assigned.Count; i++)
                    for (int j = i + 1; j < assigned.Count; j++)
                        Assert.True(SimVec3.DistanceXZ(assigned[i], assigned[j]) >= spacing - 1e-3f);
            }, iter: 200);
    }

    [Fact]
    public void BlockedSlotsAreSkipped()
    {
        var positions = Enumerable.Range(0, 10).Select(i => new SimVec3(i, 0f, -20f)).ToList();
        var targets = DestinationPlanner.Assign(positions, SimVec3.Zero, 0.85f, p => p.X < 0f);
        Assert.All(targets, t => Assert.True(t.X < 0f));
    }

    [Fact]
    public void GroupMoveArrivesWithoutOverlap()
    {
        var (world, ticks) = NewGame();
        var ids = SpawnGrid(world, 1, 10, -20f, 0f, 1.2f, 5);
        var destination = new SimVec3(10f, 0f, 0f);
        ticks.Enqueue(new MoveCommand(1, ids, destination));
        Run(ticks, 300);

        foreach (int id in ids)
        {
            var unit = world.Units[id];
            Assert.Equal(UnitBehavior.Idle, unit.Behavior);
            Assert.True(SimVec3.DistanceXZ(unit.Position, destination) <= DestinationPlanner.MaxRadius + 0.5f);
        }
        for (int i = 0; i < ids.Length; i++)
            for (int j = i + 1; j < ids.Length; j++)
                Assert.True(SimVec3.DistanceXZ(world.Units[ids[i]].Position, world.Units[ids[j]].Position) >= 2f * Radius - 0.1f);
        Assert.InRange(world.PathRequests, 1, ids.Length * 25);
    }

    // Nhóm rộng gặp tường: phải tỏa sang khoảng trống và qua cùng lúc, không xếp hàng một lối.
    [Fact]
    public void GroupUsesOpenSpaceAroundObstacleInsteadOfQueueing()
    {
        var wall = new WallPathService(-1f, 1f, -40f, 6f);
        var (world, ticks) = NewGame(wall);
        var ids = SpawnGrid(world, 1, 10, -14f, -1f, 1.2f, 2);
        var destination = new SimVec3(14f, 0f, 0f);
        ticks.Enqueue(new MoveCommand(1, ids, destination));

        var crossed = new Dictionary<int, (int Tick, float Z)>();
        for (int t = 0; t < 800; t++)
        {
            Run(ticks, 1);
            foreach (int id in ids)
            {
                var p = world.Units[id].Position;
                Assert.False(p.X > -0.9f && p.X < 0.9f && p.Z > -39.5f && p.Z < 5.9f, $"unit {id} đi xuyên tường tại {p}");
                if (!crossed.ContainsKey(id) && p.X > 2f)
                    crossed[id] = (world.CurrentTick, p.Z);
            }
            if (crossed.Count == ids.Length && world.Units.Values.All(u => u.Behavior == UnitBehavior.Idle))
                break;
        }

        Assert.Equal(ids.Length, crossed.Count);
        float spread = crossed.Values.Max(v => v.Z) - crossed.Values.Min(v => v.Z);
        int wait = crossed.Values.Max(v => v.Tick) - crossed.Values.Min(v => v.Tick);
        Assert.True(spread >= 1.5f, $"spread={spread:0.00} waitTicks={wait}");
        Assert.True(wait <= 180, $"spread={spread:0.00} waitTicks={wait}");
        Assert.All(ids, id => Assert.Equal(UnitBehavior.Idle, world.Units[id].Behavior));
        Assert.All(ids, id => Assert.True(SimVec3.DistanceXZ(world.Units[id].Position, destination) <= DestinationPlanner.MaxRadius + 0.5f));
        Assert.DoesNotContain(world.Units.Values, u => u.Behavior == UnitBehavior.Moving);
    }

    // Kịch bản nghiệm thu 4 trong core: hai nhóm đi ngược chiều trên cùng một trục.
    [Theory]
    [InlineData(25, 5, 1.5f, false)]
    [InlineData(50, 5, 1.2f, false)]
    [InlineData(50, 5, 1.2f, true)]
    public void OpposingGroupsPassWithoutDeadlock(int perGroup, int columns, float spacing, bool raisedNavmesh)
    {
        var (world, ticks) = NewGame(raisedNavmesh ? new RaisedNavmeshPathService() : null);
        float depth = (perGroup / columns - 1) * spacing;
        var left = SpawnGrid(world, 1, perGroup, -26f, -depth / 2f, spacing, columns);
        var right = SpawnGrid(world, 2, perGroup, 21f, -depth / 2f, spacing, columns);
        ticks.Enqueue(new MoveCommand(1, left, new SimVec3(20f, 0f, 0f)));
        ticks.Enqueue(new MoveCommand(2, right, new SimVec3(-20f, 0f, 0f)));

        var diffs = Run(ticks, 1200);

        Assert.All(world.Units.Values, u => Assert.Equal(UnitBehavior.Idle, u.Behavior));
        Assert.All(left, id => Assert.True(world.Units[id].Position.X > 10f, $"unit {id} dừng ở x={world.Units[id].Position.X}"));
        Assert.All(right, id => Assert.True(world.Units[id].Position.X < -10f, $"unit {id} dừng ở x={world.Units[id].Position.X}"));
        Assert.DoesNotContain(diffs.SelectMany(d => d.Alerts), a => a.Type == AlertEventType.PathBlocked);
    }

    [Fact]
    public void NewMoveReplacesPathInSameTick()
    {
        var (world, ticks) = NewGame();
        int id = world.SpawnUnit(Villager(1, 0f, 0f));
        ticks.Enqueue(new MoveCommand(1, new[] { id }, new SimVec3(30f, 0f, 0f)));
        Run(ticks, 10);

        var second = new SimVec3(0f, 0f, 30f);
        ticks.Enqueue(new MoveCommand(1, new[] { id }, second));
        var diff = Run(ticks, 1).Single();

        var unit = world.Units[id];
        Assert.Equal(second, unit.TargetPosition);
        Assert.Equal(second, unit.Waypoints[^1]);
        Assert.Contains(diff.UpdatedUnits, u => u.UnitId == id);
        Assert.True(unit.FacingY < 0.1f, "unit phải quay sang hướng đích mới ngay tick đó");
    }

    // Req 3.3 + kịch bản 6: đích trong vùng chặn → đi tới điểm gần nhất và phát đúng một alert.
    [Fact]
    public void BlockedDestinationFallsBackWithSingleAlert()
    {
        var (world, ticks) = NewGame(new BlockedRectPathService(5f, 15f, -5f, 5f));
        var ids = SpawnGrid(world, 1, 6, -10f, 0f, 1.2f, 3);
        ticks.Enqueue(new MoveCommand(1, new[] { ids[0] }, new SimVec3(7f, 0f, 0f)));
        var first = Run(ticks, 1).Single();

        var alert = Assert.Single(first.Alerts);
        Assert.Equal(AlertEventType.PathBlocked, alert.Type);
        Assert.Equal(4.99f, world.Units[ids[0]].TargetPosition.X, 2);

        ticks.Enqueue(new MoveCommand(1, ids[1..], new SimVec3(10f, 0f, 0f)));
        var group = Run(ticks, 1).Single();
        Assert.Single(group.Alerts);
        Assert.All(ids[1..], id => Assert.True(world.Units[id].TargetPosition.X < 5f));
    }

    private sealed class RecordingMovement : IMovementAlgorithm
    {
        public List<int> DirectiveCounts { get; } = new();
        public UnitState PrepareSpawn(UnitState template) => template;
        public MovementTickResult Advance(MovementTickInput input)
        {
            DirectiveCounts.Add(input.Directives.Count);
            var updates = input.Directives.OfType<MoveUnits>().SelectMany(m => m.UnitIds)
                .Distinct().Select(id => new MovementUpdate(
                    input.Units.Single(u => u.UnitId == id) with { Behavior = UnitBehavior.Moving, TargetPosition = new SimVec3(7f, 0f, 0f) },
                    MovementUpdateKind.FullState));
            return new MovementTickResult(updates.ToList(), new List<AlertEvent>(), 1);
        }
    }

    [Fact]
    public void SimulationDelegatesMovementWithoutChangingCommandOrder()
    {
        var movement = new RecordingMovement();
        var world = new WorldSimulation(movement);
        int a = world.SpawnUnit(new UnitState { PlayerId = 1, Position = SimVec3.Zero });
        int b = world.SpawnUnit(new UnitState { PlayerId = 2, Position = new SimVec3(3f, 0f, 0f) });
        var ticks = new TickSystem(world);
        ticks.Enqueue(new MoveCommand(1, new[] { a }, new SimVec3(2f, 0f, 0f)));
        ticks.Enqueue(new MoveCommand(2, new[] { b }, new SimVec3(1f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.Equal(new[] { 2 }, movement.DirectiveCounts);
        Assert.Equal(new[] { a, b }, diff.UpdatedUnits.Select(u => u.UnitId));
        Assert.Equal(1, world.PathRequests);
    }

    [Fact]
    public void HoldPositionUnitIsNeverPushed()
    {
        var (world, ticks) = NewGame();
        int holder = world.SpawnUnit(Villager(1, 5f, 0f));
        int walker = world.SpawnUnit(Villager(1, 0f, 0f));
        ticks.Enqueue(new HoldPositionCommand(1, new[] { holder }));
        ticks.Enqueue(new MoveCommand(1, new[] { walker }, new SimVec3(10f, 0f, 0f)));
        Run(ticks, 200);

        Assert.Equal(new SimVec3(5f, 0f, 0f), world.Units[holder].Position);
        Assert.Equal(UnitBehavior.Idle, world.Units[walker].Behavior);
        Assert.True(world.Units[walker].Position.X > 9f);
    }
}
