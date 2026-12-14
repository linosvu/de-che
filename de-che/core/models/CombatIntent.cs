namespace DeChe.Core.Models;

public record CombatIntent
{
    public static CombatStance StanceOf(UnitState unit) => unit.Combat?.Stance
        ?? (unit.Behavior == UnitBehavior.HoldPosition ? CombatStance.StandGround : CombatStance.Aggressive);
    public UnitOrder Order { get; init; }
    public CombatStance Stance { get; init; }
    public SimVec3? Goal { get; init; }
    public int? CommandTargetId { get; init; }
    public SimVec3 Anchor { get; init; }
    public int EngagementTick { get; init; }
    public SimVec3? LastSeenTarget { get; init; }
    public int? RejectedTargetId { get; init; }
    public int RetryAfterTick { get; init; }
    public SimVec3 ProgressPosition { get; init; }
    public int ProgressTick { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SimVec3? ChaseGoal { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ChasePlanTick { get; init; }

    public static CombatIntent Of(UnitState unit) => unit.Combat ?? new()
    {
        Order = unit.AttackOrdered ? UnitOrder.Attack : unit.Behavior == UnitBehavior.AttackMoving
            ? UnitOrder.AttackMove : unit.PatrolPoints.Length >= 2 ? UnitOrder.Patrol : UnitOrder.None,
        Stance = unit.Behavior == UnitBehavior.HoldPosition ? CombatStance.StandGround : CombatStance.Aggressive,
        Anchor = unit.Position,
        Goal = unit.Behavior == UnitBehavior.AttackMoving ? unit.TargetPosition : null,
        CommandTargetId = unit.AttackOrdered ? unit.AttackTargetId : null,
    };

    public static CombatIntent Reset(UnitState unit) => new() { Stance = Of(unit).Stance, Anchor = unit.Position };
}
