using DeChe.Core.Models;

namespace DeChe.Core.Movement;

public interface IMovementAlgorithm
{
    UnitState PrepareSpawn(UnitState template);
    MovementTickResult Advance(MovementTickInput input);
}

public sealed record MovementTickInput(
    IReadOnlyList<UnitState> Units,
    IReadOnlyList<MovementDirective> Directives);

public abstract record MovementDirective(int[] UnitIds);

public sealed record MoveUnits(int[] UnitIds, SimVec3 Destination) : MovementDirective(UnitIds);

public sealed record StopUnits(int[] UnitIds, UnitBehavior FinalBehavior) : MovementDirective(UnitIds);

public enum MovementUpdateKind { MotionOnly, FullState }

public readonly record struct MovementUpdate(UnitState State, MovementUpdateKind Kind);

public sealed record MovementTickResult(
    IReadOnlyList<MovementUpdate> Updates,
    IReadOnlyList<AlertEvent> Alerts,
    int PathRequests);
