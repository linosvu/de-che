using DeChe.Core.Models;

namespace DeChe.Core.Systems;

public static class WallConstructionPlan
{
    // Called only on an explicit resume order, never as a per-tick global search.
    public static int[] Remaining(IDictionary<int,BuildingState> buildings,BuildingState clicked)
    {
        if(clicked.BuildingType!="stone_wall")return [];
        bool Pending(BuildingState b)=>b.PlayerId==clicked.PlayerId && b.BuildingType=="stone_wall"
            && b.Status==BuildingStatus.UnderConstruction && b.CurrentHp>0 && b.CurrentHp<b.MaxHp;
        var candidates=buildings.Values.Where(Pending).ToDictionary(b=>b.BuildingId);
        var remaining=new List<BuildingState>();
        if(clicked.WallLineId!=0)
            remaining.AddRange(candidates.Values.Where(b=>b.WallLineId==clicked.WallLineId && b.BuildingId!=clicked.BuildingId));
        else
        {
            // Old saves lack line IDs. Recover touching unfinished legacy sections only.
            var open=new Queue<BuildingState>();open.Enqueue(clicked);candidates.Remove(clicked.BuildingId);
            while(open.Count>0 && remaining.Count<ConstructionSystem.MaxBuildQueue)
            {
                var current=open.Dequeue();
                foreach(var b in candidates.Values.Where(b=>b.WallLineId==0
                    && Math.Abs(b.Position.X-current.Position.X)<=2.01f
                    && Math.Abs(b.Position.Z-current.Position.Z)<=2.01f
                    && Math.Abs(b.Position.Y-current.Position.Y)<=.8f).OrderBy(b=>b.BuildingId).ToArray())
                {
                    if(remaining.Count>=ConstructionSystem.MaxBuildQueue)break;
                    candidates.Remove(b.BuildingId);remaining.Add(b);open.Enqueue(b);
                }
            }
        }
        var order=new List<int>();var position=clicked.Position;
        while(remaining.Count>0 && order.Count<ConstructionSystem.MaxBuildQueue)
        {
            var next=remaining.OrderBy(b=>SimVec3.DistanceXZ(position,b.Position)).ThenBy(b=>b.BuildingId).First();
            order.Add(next.BuildingId);position=next.Position;remaining.Remove(next);
        }
        return order.ToArray();
    }
}
