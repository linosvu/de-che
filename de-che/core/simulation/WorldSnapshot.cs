using DeChe.Core.Models;

namespace DeChe.Core.Simulation;

// Ảnh trận dùng để ghi file. Checksum nằm ở header, trường này để trống trong phần được băm.
public record WorldSnapshot
{
    public int TickNumber { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DeChe.Core.Map.MapTerrain? Terrain { get; init; }
    public float GameSpeedMultiplier { get; init; } = 1f;
    public int NextEntityId { get; init; } = 1;
    public bool IsFinished { get; init; }
    public List<int> MatchPlayers { get; init; } = new();
    public List<AiSnapshot> Opponents { get; init; } = new();
    public List<UnitState> Units { get; init; } = new();
    public List<BuildingState> Buildings { get; init; } = new();
    public List<ResourceNodeState> Resources { get; init; } = new();
    public List<Stockpile> Stockpiles { get; init; } = new();
    public List<TechTreeState> TechTrees { get; init; } = new();
    public List<FogOfWarState> FogStates { get; init; } = new();
    public WinConditionConfig WinConfig { get; init; } = new();
    public List<PlayerVictoryHold> VictoryHolds { get; init; } = new();
    public string Checksum { get; init; } = "";
}

public record PlayerVictoryHold(int PlayerId, int HeldRelics = 0, float WonderHoldSeconds = 0f, float RelicHoldSeconds = 0f);

public record ObservedBuilding(int BuildingId, string BuildingType, SimVec3 Position);
public record AiSnapshot(int PlayerId, AiDifficulty Difficulty, int LastAttackTick)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ObservedBuilding>? KnownBuildings { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ExplorationIndex { get; init; }
}

public class SaveLoadException : Exception
{
    public SaveLoadException(string message) : base(message) { }
}
