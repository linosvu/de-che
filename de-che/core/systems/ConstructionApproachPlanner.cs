using DeChe.Core.Data;
using DeChe.Core.Models;

namespace DeChe.Core.Systems;

// Per-world work-point cache. Search reachable perimeter cells, not a nearest
// geometric point that may lie behind a finished wall or on an isolated ledge.
public sealed class ConstructionApproachPlanner
{
    private sealed record Plan(int Building,long Revision,SimVec3 Goal,bool Found,int RetryTick);
    private readonly Dictionary<int,Plan> _plans=new();
    public void Clear()=>_plans.Clear();
    public void Prune(IDictionary<int,UnitState> units)
    {
        foreach(int id in _plans.Keys.Where(id=>!units.TryGetValue(id,out var u)
            || u.ConstructionBuildingId is null || u.CurrentHp<=0).ToArray())_plans.Remove(id);
    }
    public bool TryFind(UnitState unit,BuildingState building,BuildingDefinition def,WalkabilityGrid? grid,int tick,out SimVec3 goal)
    {
        float radius=def.InteractionRadius>0?def.InteractionRadius:ResourceSystem.InteractionRadius;
        if(grid is null){goal=ResourceSystem.StandPoint(unit,building.Position,def.FootprintX,def.FootprintZ);return true;}
        if(_plans.TryGetValue(unit.UnitId,out var old) && old.Building==building.BuildingId && old.Revision==grid.Revision)
        {
            goal=old.Goal;
            if(old.Found && unit.Behavior==UnitBehavior.Moving
                && SimVec3.DistanceXZ(unit.TargetPosition,goal)<.25f)return true;
            if(tick<old.RetryTick)return false;
        }
        var site=new ResourceNodeState{ResourceId=building.BuildingId,Position=building.Position,
            FootprintX=def.FootprintX,FootprintZ=def.FootprintZ,Amount=1};
        bool found=ResourceSearch.Find([site],unit,site.Type,site.Position,0,null,grid,out goal,
            out _,out _,maxVisits:24000,interactionRadius:_=>radius) is not null;
        if(found)goal=goal with{Y=grid.SampleHeight(goal)};
        _plans[unit.UnitId]=new(building.BuildingId,grid.Revision,goal,found,tick+(found?20:40));
        return found;
    }
}
