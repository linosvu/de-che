using DeChe.Core.Models;
namespace DeChe.Core.Systems;
public static class WallLine
{
    public const int MaxSegments=20;
    public static SimVec3 Snap(SimVec3 p)=>new(MathF.Round(p.X/2)*2,p.Y,MathF.Round(p.Z/2)*2);
    public static IReadOnlyList<SimVec3> Points(SimVec3 from,SimVec3 to)
    {
        from=Snap(from);to=Snap(to);
        int x=(int)(from.X/2),z=(int)(from.Z/2),ex=(int)(to.X/2),ez=(int)(to.Z/2);
        int dx=Math.Abs(ex-x),dz=Math.Abs(ez-z),sx=x<ex?1:-1,sz=z<ez?1:-1,err=dx-dz;
        var result=new List<SimVec3>();
        while(result.Count<MaxSegments)
        {
            result.Add(new(x*2,from.Y,z*2));if(x==ex&&z==ez)break;
            int e=err*2;if(e>-dz){err-=dz;x+=sx;}if(e<dx){err+=dx;z+=sz;}
        }
        return result;
    }
}
