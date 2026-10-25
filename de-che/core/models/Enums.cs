namespace DeChe.Core.Models;

public enum UnitBehavior { Idle, Moving, Attacking, Gathering, HoldPosition, Patrolling, Dead }
public enum ArmorClass { Infantry, Cavalry, Siege, Building, Warship }
public enum FormationType { Line, Box, Scatter }
public enum BuildingStatus { Placing, UnderConstruction, Complete, Destroyed }
public enum ResourceType { Food, Wood, Gold, Stone }
public enum Age { Bronze, Feudal, Castle, Imperial }
public enum FogStatus : byte { Unseen = 0, Explored = 1, Visible = 2 }
public enum WinMode { Annihilation, Wonder, Relics }

public enum AlertEventType
{
    UnitUnderAttack,
    ProductionComplete,
    LowResource,
    PathBlocked,
    BuildingExitBlocked,
    AgeAdvanceComplete,
    Error,
}
