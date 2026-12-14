using DeChe.Core.Models;
using DeChe.Core.Simulation;
namespace DeChe.Core.Systems;
public sealed record WallPlacementCell(SimVec3 Position,string Status);
public static class WallPlacementPlan
{
    public static IReadOnlyList<WallPlacementCell> Preview(WorldSimulation world,int player,SimVec3 from,SimVec3 to)
    {
        var result=new List<WallPlacementCell>();
        int stone=world.Stockpiles.TryGetValue(player,out var pile)?pile.Stone:0;
        if(!world.Data.TryGetBuilding("stone_wall",out var def))return result;
        bool stopped=false;
        foreach(var p in WallLine.Points(from,to))
        {
            bool existing=world.Buildings.Values.Any(b=>b.PlayerId==player&&b.BuildingType=="stone_wall"
                &&b.Status!=BuildingStatus.Destroyed&&SimVec3.DistanceXZ(b.Position,p)<.1f);
            string status=existing?"existing":stopped?"skipped":def.Age>TechTreeSystem.Current(world,player)?"age":
                !PlacementSystem.IsValid(world,p,"stone_wall",player)?"blocked":stone<def.Cost.Stone?"unaffordable":"valid";
            if(status=="valid")stone-=def.Cost.Stone;
            else if(status!="existing")stopped=true;
            result.Add(new(p,status));
        }
        return result;
    }
}
