using DeChe.Core.Models;

namespace DeChe.Core.Commands;

public interface IGameCommand
{
    int PlayerId { get; }
    int TargetEntityId => -1;
}

public record MoveCommand(int PlayerId, int[] UnitIds, SimVec3 Destination) : IGameCommand;

public record AttackCommand(int PlayerId, int[] UnitIds, int TargetId) : IGameCommand
{
    public int TargetEntityId => TargetId;
}

public record BuildCommand(int PlayerId, int VillagerId, string BuildingType, SimVec3 Position) : IGameCommand;

public record ProduceUnitCommand(int PlayerId, int BuildingId, string UnitType) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record ResearchCommand(int PlayerId, int BuildingId, string ResearchId) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record SetFormationCommand(int PlayerId, int[] UnitIds, FormationType Formation) : IGameCommand;
public record SetGameSpeedCommand(int PlayerId, float Multiplier) : IGameCommand;

public record CancelProductionCommand(int PlayerId, int BuildingId, int QueueIndex) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record GatherCommand(int PlayerId, int[] UnitIds, int ResourceId) : IGameCommand
{
    public int TargetEntityId => ResourceId;
}

public record RepairCommand(int PlayerId, int VillagerId, int BuildingId) : IGameCommand
{
    public int TargetEntityId => BuildingId;
}

public record PatrolCommand(int PlayerId, int[] UnitIds, SimVec3[] Waypoints) : IGameCommand;
public record StopCommand(int PlayerId, int[] UnitIds) : IGameCommand;
public record HoldPositionCommand(int PlayerId, int[] UnitIds) : IGameCommand;
public record AdvanceAgeCommand(int PlayerId) : IGameCommand;
