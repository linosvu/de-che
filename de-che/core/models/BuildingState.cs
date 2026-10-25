namespace DeChe.Core.Models;

public record BuildingState
{
    public int BuildingId { get; init; }
    public int PlayerId { get; init; }
    public string BuildingType { get; init; } = "";

    public SimVec3 Position { get; init; }
    public float RotationY { get; init; }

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
}

public record ProductionQueueItem(string EntityType, float TimeRemaining, ResourceCost Cost);
