using System.Diagnostics;
using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

/// <summary>
/// Gate quy mô: 3000 unit × 200 tick, tick trung bình &lt; 20 ms (máy CI có thể lỏng hơn).
/// Dùng StraightLinePathService để đo simulation thuần, không phụ thuộc NavigationServer.
/// </summary>
public class ScalePerfTests
{
    private static readonly string DataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public ScalePerfTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    [Fact]
    public void ThreeThousandUnitsTickUnderBudget()
    {
        Assert.True(Directory.Exists(DataDir), DataDir);
        var registry = LoadRegistry();
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        const int perPlayer = 1500;
        const float spacing = 2.5f;
        int columns = (int)MathF.Ceiling(MathF.Sqrt(perPlayer));
        for (int player = 1; player <= 2; player++)
        {
            float originX = player == 1 ? -80f : 80f;
            for (int i = 0; i < perPlayer; i++)
            {
                var pos = new SimVec3(originX + (i % columns) * spacing, 0f, (i / columns) * spacing);
                string type = i % 5 == 0 ? "archer" : "militiaman";
                world.SpawnUnit(registry.CreateUnitState(type, player, pos));
            }
        }
        Assert.Equal(3000, world.Units.Count);

        var ticks = new TickSystem(world);
        // Warmup JIT
        for (int t = 0; t < 20; t++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));

        // Phát lệnh move theo nhóm để kích hoạt combat + separation
        var p1 = world.Units.Values.Where(u => u.PlayerId == 1).Select(u => u.UnitId).Take(200).ToArray();
        var p2 = world.Units.Values.Where(u => u.PlayerId == 2).Select(u => u.UnitId).Take(200).ToArray();
        ticks.Enqueue(new MoveCommand(1, p1, new SimVec3(20f, 0f, 40f)));
        ticks.Enqueue(new MoveCommand(2, p2, new SimVec3(-20f, 0f, 40f)));

        var sw = Stopwatch.StartNew();
        const int measureTicks = 200;
        for (int t = 0; t < measureTicks; t++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        sw.Stop();

        double avgMs = sw.Elapsed.TotalMilliseconds / measureTicks;
        // Ngân sách 20 ms/tick trên máy dev; CI/máy yếu cho phép 40 ms để không flaky.
        double budget = Environment.GetEnvironmentVariable("DECHE_PERF_STRICT") == "1" ? 20.0 : 40.0;
        _output.WriteLine($"PERF 3000 unit: tick avg {avgMs:F2} ms (ngân sách {budget} ms)");
        Assert.True(avgMs < budget,
            $"tick avg {avgMs:F2} ms vượt ngân sách {budget} ms (3000 unit × {measureTicks} tick)");
    }

    [Fact]
    public void ThousandUnitsTickUnderBudget()
    {
        Assert.True(Directory.Exists(DataDir), DataDir);
        var registry = LoadRegistry();
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        const int perPlayer = 500;
        for (int player = 1; player <= 2; player++)
        {
            float originX = player == 1 ? -40f : 40f;
            for (int i = 0; i < perPlayer; i++)
            {
                var pos = new SimVec3(originX + (i % 25) * 2f, 0f, (i / 25) * 2f);
                world.SpawnUnit(registry.CreateUnitState("militiaman", player, pos));
            }
        }
        var ticks = new TickSystem(world);
        for (int t = 0; t < 10; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        var sw = Stopwatch.StartNew();
        const int measureTicks = 200;
        for (int t = 0; t < measureTicks; t++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        sw.Stop();

        double avgMs = sw.Elapsed.TotalMilliseconds / measureTicks;
        double budget = Environment.GetEnvironmentVariable("DECHE_PERF_STRICT") == "1" ? 10.0 : 25.0;
        _output.WriteLine($"PERF 1000 unit: tick avg {avgMs:F2} ms (ngân sách {budget} ms)");
        Assert.True(avgMs < budget, $"1000-unit tick avg {avgMs:F2} ms vượt {budget} ms");
    }

    private static DataRegistry LoadRegistry()
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(registry.Errors);
        return registry;
    }
}
