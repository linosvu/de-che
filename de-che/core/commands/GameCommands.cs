using DeChe.Core.Models;

namespace DeChe.Core.Commands;

public interface IGameCommand
{
    int PlayerId { get; }
    int TargetEntityId => -1;
}

public record MoveCommand(int PlayerId, int[] UnitIds, SimVec3 Destination) : IGameCommand;

/// <summary>Đi tới đích; gặp địch thì đánh rồi tiếp tục (không quay lại như Patrol).</summary>
public record AttackMoveCommand(int PlayerId, int[] UnitIds, SimVec3 Destination) : IGameCommand;

public record AttackCommand(int PlayerId, int[] UnitIds, int TargetId) : IGameCommand
{
    public int TargetEntityId => TargetId;
}

public record BuildCommand(int PlayerId, int[] UnitIds, string BuildingType, SimVec3 Position, bool Append = false, float RotationY = 0f) : IGameCommand;
public record BuildWallLineCommand(int PlayerId,int[] UnitIds,SimVec3 From,SimVec3 To,bool Append=false):IGameCommand;

public record SetFormationCommand(int PlayerId, int[] UnitIds, FormationType Formation, int RankWidth = 0) : IGameCommand;

public record ProduceUnitCommand(int PlayerId, int BuildingId, string UnitType) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record ResearchCommand(int PlayerId, int BuildingId, string ResearchId) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record SetGameSpeedCommand(int PlayerId, float Multiplier) : IGameCommand;

public record CancelProductionCommand(int PlayerId, int BuildingId, int QueueIndex) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record GatherCommand(int PlayerId, int[] UnitIds, int ResourceId, int BuildingId = 0, bool Distribute = false) : IGameCommand
{
    public int TargetEntityId => BuildingId > 0 ? BuildingId : ResourceId;
}

public record RepairCommand(int PlayerId, int[] UnitIds, int BuildingId) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record DeleteBuildingCommand(int PlayerId, int BuildingId) : IGameCommand;

public record PatrolCommand(int PlayerId, int[] UnitIds, SimVec3[] Waypoints) : IGameCommand;
public record StopCommand(int PlayerId, int[] UnitIds) : IGameCommand;
public record HoldPositionCommand(int PlayerId, int[] UnitIds) : IGameCommand;
public record SetCombatStanceCommand(int PlayerId, int[] UnitIds, CombatStance Stance) : IGameCommand;
public record AdvanceAgeCommand(int PlayerId) : IGameCommand;

public record TradeCommand(int PlayerId, int BuildingId, bool Sell, ResourceType Resource, int Batches = 1) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}
