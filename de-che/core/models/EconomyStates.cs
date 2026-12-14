namespace DeChe.Core.Models;

public record ResourceNodeState
{
    public int ResourceId { get; init; }
    public ResourceType Type { get; init; }
    public SimVec3 Position { get; init; }
    public int Amount { get; init; }
    // Positive: map-authored patch. Negative: inferred once for legacy maps.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int WorksiteId { get; init; }
    // Kích thước footprint trên mặt XZ. Tầm thu thập đo tới cạnh, không đo tới tâm.
    public float FootprintX { get; init; } = 1f;
    public float FootprintZ { get; init; } = 1f;
}

public record ResourceCost(int Food = 0, int Wood = 0, int Gold = 0, int Stone = 0);

public record Stockpile
{
    public const int MaxPerResource = 99_999;

    public int PlayerId { get; init; }
    public int Food { get; init; }
    public int Wood { get; init; }
    public int Gold { get; init; }
    public int Stone { get; init; }
    public int CurrentPopulation { get; init; }
    public int PopulationCap { get; init; }
}

public record TechTreeState
{
    public int PlayerId { get; init; }
    public Age CurrentAge { get; init; }
    public HashSet<string> CompletedResearch { get; init; } = new();
    public string? InProgressResearchId { get; init; }
    public float ResearchProgress { get; init; }
    public bool IsAdvancingAge { get; init; }
    public float AgeAdvanceProgress { get; init; }
}

public record FogOfWarState
{
    public int PlayerId { get; init; }
    public int MapWidthPixels { get; init; }
    public int MapHeightPixels { get; init; }
    public byte[] PixelData { get; init; } = Array.Empty<byte>();
}

public record WinConditionConfig(
    WinMode Mode = WinMode.Annihilation,
    int RelicCount = 0,
    float WonderDuration = 600f);

public record AlertEvent
{
    public AlertEventType Type { get; init; }
    public SimVec3 WorldPosition { get; init; }
    public ResourceType? ResourceType { get; init; }
    public int EntityId { get; init; } = -1;
    public int PlayerId { get; init; } = -1;
    public string Message { get; init; } = "";
}
