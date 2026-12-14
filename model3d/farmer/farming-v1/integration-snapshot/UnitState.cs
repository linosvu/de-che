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
    // Lộ trình tuần tra lặp. Rỗng nghĩa là không tuần tra.
    public SimVec3[] PatrolPoints { get; init; } = Array.Empty<SimVec3>();
    public int PatrolIndex { get; init; }

    // Phát hiện kẹt: số tick chưa rút ngắn quãng còn lại thêm được một ngưỡng so với ProgressMark.
    public int StuckTicks { get; init; }
    public float ProgressMark { get; init; } = float.MaxValue;

    public int MaxHp { get; init; }
    public int CurrentHp { get; init; }
    public int Damage { get; init; }
    public int Armor { get; init; }
    // Giáp thêm khi bị đánh từ tầm xa (AttackRange > cận chiến).
    public int ArmorVsRanged { get; init; }
    public float AttackRange { get; init; }
    public float Speed { get; init; }                 // wu/s
    public float Cooldown { get; init; }
    public float LineOfSight { get; init; } = 6.0f;
    // Giây cần đứng yên trước phát đầu; 0 = không triển khai.
    public float DeployTime { get; init; }
    // Thời gian đã đứng yên khi triển khai. move/stop đưa về 0.
    public float DeployCredit { get; init; }
    public float AgentRadius { get; init; } = 0.5f;
    public ArmorClass ArmorClass { get; init; }
    public Dictionary<ArmorClass, int> DamageBonus { get; init; } = new();
    public Dictionary<string, int> DamageBonusVsUnitType { get; init; } = new();

    public UnitBehavior Behavior { get; init; }
    // Optional so existing save checksums remain valid. Behavior is the current
    // action; this record retains the command and stance across interruptions.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CombatIntent? Combat { get; init; }
    public int? AttackTargetId { get; init; }
    public bool AttackOrdered { get; init; }
    public bool AttackMarching { get; init; }
    public int AttackPauseTicks { get; init; }
    public float CooldownRemaining { get; init; }

    public int? GatheringResourceId { get; init; }
    public int? GatheringBuildingId { get; init; }
    public int? ConstructionBuildingId { get; init; }
    // Các móng sẽ xây sau công trình đang làm, theo thứ tự được đặt.
    public int[] BuildOrder { get; init; } = Array.Empty<int>();
    // Farms in this construction order, worked only after all foundations are finished.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int[]? FarmWorkOrder { get; init; }
    public bool IsRepairing { get; init; }
    public ResourceType? GatherType { get; init; }
    // Last source position; the worksite remains fixed across source/deposit changes.
    public SimVec3 GatherAnchor { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int GatherWorksiteId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? GatherDropOffId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int GatherRetryTick { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool GatherNeedsSearch { get; init; }
    // Explicit click intent survives path retries, deposits and save/load.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GatherOrderState? GatherOrder { get; init; }
    // A suspended/finished job is distinct from the currently executing action.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WorkerJobMemory? PreviousWork { get; init; }
    public int CarriedAmount { get; init; }
    // Phần nghìn tài nguyên đã tích mà chưa lấy đủ 1 đơn vị. Nghiên cứu tăng tốc độ thu thì số này dồn tới lần lấy thêm.
    public int GatherMilli { get; init; }
    public ResourceType? CarriedResourceType { get; init; }
    // Visual provenance belongs to cargo, not the current job; survives manual orders/save.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CarriedFromFarm { get; init; }
    public FormationType? CurrentFormation { get; init; }
    public int? FormationGroupId { get; init; }
    /// <summary>Số cột đội hình Custom; 0 = tự tính theo √n.</summary>
    public int RankWidth { get; init; }
}

public sealed record GatherOrderState(SimVec3 Position, bool Arriving = true);
public sealed record WorkerJobMemory(ResourceType Type, SimVec3 Anchor, int? ResourceId = null,
    int WorksiteId = 0, int? FarmId = null, bool Worked = false, int RetryTick = 0);
