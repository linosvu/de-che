namespace DeChe.Core.Models;

public record BuildingState
{
    public int BuildingId { get; init; }
    public int PlayerId { get; init; }
    public string BuildingType { get; init; } = "";

    public SimVec3 Position { get; init; }
    public float RotationY { get; init; }

    // Shared by foundations from one wall drag; zero denotes legacy/unassigned walls.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int WallLineId { get; init; }

    public int MaxHp { get; init; }
    public int CurrentHp { get; init; }
    public int Armor { get; init; }
    public float LineOfSight { get; init; }

    public BuildingStatus Status { get; init; }
    public List<int> AssignedVillagerIds { get; init; } = new();

    public List<ProductionQueueItem> ConstructionQueue { get; init; } = new();
    public float ProductionProgress { get; init; }

    public SimVec3 ExitOffset { get; init; }
    public int ExitBlockedTicks { get; init; }
    public bool ProductionHalted { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ProductionPopulationBlocked { get; init; }

    // Phần máu đã xây thêm sau mốc 1 HP, để nhiều dân làng cộng dồn mà không mất phần lẻ.
    public float BuildCredit { get; init; }
    public float RepairCredit { get; init; }
    public ResourceCost? PaidCost { get; init; }

    // Null identifies saves made before fields had finite food. Zero stays depleted.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? FoodRemaining { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int FoodCapacity { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsDepletedFarm => BuildingType == "farm" && Status == BuildingStatus.Complete && FoodRemaining == 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsInteractable => CurrentHp > 0 && (Status is BuildingStatus.UnderConstruction or BuildingStatus.Complete) && !IsDepletedFarm;

    // Land reservation and walking collision are independent. Fields reserve
    // their plot while alive, but never obstruct movement (including foundations).
    [System.Text.Json.Serialization.JsonIgnore]
    public bool OccupiesLand => (Status is BuildingStatus.UnderConstruction or BuildingStatus.Complete)
        && !IsDepletedFarm;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool BlocksMovement => OccupiesLand && CurrentHp > 0 && BuildingType != "farm";

    public int? AttackTargetId { get; init; }
    public float CooldownRemaining { get; init; }
    public int AttackPauseTicks { get; init; }

    // Một nghiên cứu tại một lúc. Tick còn lại giảm sau tick nhận lệnh.
    public string ActiveResearchId { get; init; } = "";
    public int ResearchTicksLeft { get; init; }
    public int ResearchTicksTotal { get; init; }
    public ResourceCost ResearchPaid { get; init; } = new();
}

public record ProductionQueueItem(string EntityType, float TimeRemaining, ResourceCost Cost);
