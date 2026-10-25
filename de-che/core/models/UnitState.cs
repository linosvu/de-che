namespace DeChe.Core.Models;

public record UnitState
{
    public int UnitId { get; init; }
    public int PlayerId { get; init; }
    public string UnitType { get; init; } = "";

    public SimVec3 Position { get; init; }
    public SimVec3 TargetPosition { get; init; }
    public float FacingY { get; init; }               // radian quanh trục Y

    // Waypoint tính một lần khi nhận lệnh (IPathService), đi tuần tự mỗi tick
    public SimVec3[] Waypoints { get; init; } = Array.Empty<SimVec3>();
    public int WaypointIndex { get; init; }

    // Phát hiện kẹt: số tick chưa rút ngắn quãng còn lại thêm được một ngưỡng so với ProgressMark.
    public int StuckTicks { get; init; }
    public float ProgressMark { get; init; } = float.MaxValue;

    public int MaxHp { get; init; }
    public int CurrentHp { get; init; }
    public int Damage { get; init; }
    public int Armor { get; init; }
    public float AttackRange { get; init; }
    public float Speed { get; init; }                 // wu/s
    public float Cooldown { get; init; }
    public float LineOfSight { get; init; } = 6.0f;
    public float AgentRadius { get; init; } = 0.5f;
    public ArmorClass ArmorClass { get; init; }
    public Dictionary<ArmorClass, int> DamageBonus { get; init; } = new();

    public UnitBehavior Behavior { get; init; }
    public int? AttackTargetId { get; init; }
    public float CooldownRemaining { get; init; }
    public int? GatheringResourceId { get; init; }
    public int CarriedAmount { get; init; }
    public ResourceType? CarriedResourceType { get; init; }
    public FormationType? CurrentFormation { get; init; }
    public int? FormationGroupId { get; init; }
}
