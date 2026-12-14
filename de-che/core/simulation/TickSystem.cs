using System.Diagnostics.CodeAnalysis;
using DeChe.Core.Commands;

namespace DeChe.Core.Simulation;

public class TickSystem
{
    public const double BaseTickSeconds = 0.05;
    private const int MaxCatchUpTicks = 5;
    private const double TimeEpsilon = 1e-9;
    private static readonly float[] ValidSpeeds = { 0f, 0.5f, 1f, 1.5f, 2f };

    private readonly WorldSimulation _world;
    private readonly List<IGameCommand> _pendingCommands = new();
    private double _accumulator;

    public TickSystem(WorldSimulation world) => _world = world;

    public int CurrentTick => _world.CurrentTick;
    public float GameSpeedMultiplier { get; private set; } = 1f;
    public bool IsPaused => GameSpeedMultiplier == 0f;
    public double TickIntervalSeconds => IsPaused ? double.PositiveInfinity : BaseTickSeconds / GameSpeedMultiplier;

    public void ResetClock() => _accumulator = 0;

    public bool SetGameSpeed(float multiplier)
    {
        if (Array.IndexOf(ValidSpeeds, multiplier) < 0)
            return false;
        GameSpeedMultiplier = multiplier;
        return true;
    }

    // Đổi tốc độ có hiệu lực ngay (kể cả khi đang pause); lệnh khác chờ tick kế tiếp.
    public void Enqueue(IGameCommand command)
    {
        if (command is SetGameSpeedCommand speed)
            SetGameSpeed(speed.Multiplier);
        else
            _pendingCommands.Add(command);
    }

    // Mỗi lần gọi chạy tối đa một tick. Caller lặp TryAdvance(0, ...) để bắt kịp khi khung hình dài.
    public bool TryAdvance(double deltaSeconds, [NotNullWhen(true)] out SimulationDiff? diff)
    {
        diff = null;
        if (IsPaused || _world.IsFinished)
        {
            _accumulator = 0;
            return false;
        }

        double interval = TickIntervalSeconds;
        _accumulator = Math.Min(_accumulator + Math.Max(0, deltaSeconds), interval * MaxCatchUpTicks);
        if (_accumulator + TimeEpsilon < interval)
            return false;

        _accumulator = Math.Max(0, _accumulator - interval);
        var commands = _pendingCommands.ToArray();
        _pendingCommands.Clear();
        diff = _world.ProcessTick(commands, GameSpeedMultiplier);
        return true;
    }
}
