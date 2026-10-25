using DeChe.Core.Models;

namespace DeChe.Core.Simulation;

public record SimulationDiff
{
    public int Tick { get; init; }
    public float GameSpeedMultiplier { get; init; }
    public List<UnitState> UpdatedUnits { get; init; } = new();
    public List<UnitMotion> MovedUnits { get; init; } = new();   // chỉ đổi vị trí/hướng; không trùng UpdatedUnits
    public List<int> RemovedUnitIds { get; init; } = new();
    public List<BuildingState> UpdatedBuildings { get; init; } = new();
    public List<int> RemovedBuildingIds { get; init; } = new();
    public List<ResourceNodeState> UpdatedResources { get; init; } = new();
    public List<int> RemovedResourceIds { get; init; } = new();
    public List<Stockpile> UpdatedStockpiles { get; init; } = new();
    public List<FogOfWarState> UpdatedFogStates { get; init; } = new();
    public List<PlayerAgeUpdate> PlayerAgeUpdates { get; init; } = new();
    public GameResult? GameResult { get; init; }
    public List<AlertEvent> Alerts { get; init; } = new();
}

public record PlayerAgeUpdate
{
    public int PlayerId { get; init; }
    public Age CurrentAge { get; init; }
    public bool AdvanceAvailable { get; init; }
    public bool AdvanceInProgress { get; init; }
    public float AdvanceProgress { get; init; }
}

public readonly record struct UnitMotion(int UnitId, SimVec3 Position, float FacingY);

public record GameResult(int WinnerPlayerId, WinMode Mode);
