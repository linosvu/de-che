using DeChe.Core.Models;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ResourceSearchSliceV1Tests
{
    private static UnitState Worker => new() { UnitId=7, Position=new(-10,0,0), AgentRadius=.4f };
    private static ResourceNodeState Source => new() { ResourceId=1, Position=new(10,0,0), Amount=100 };

    [Fact]
    public void SmallSlicesEventuallyReachTheSameGoalAsOneCompleteSearch()
    {
        var grid=WalkabilityGrid.OpenFlat(32);
        var workspace=new ResourceSearchWorkspace();
        var node=Source;
        ResourceNodeState? result=null;
        int total=0;
        for(int i=0;i<100 && result is null;i++)
        {
            node=node with { Amount=100-i };
            result=ResourceSearch.Find([node],Worker,node.Type,node.Position,0,null,grid,out var point,
                out var status,out int visits,maxVisits:5,workspace:workspace);
            Assert.InRange(visits,0,5); total+=visits;
            if(result is not null)
            {
                Assert.Equal(node,result);
                Assert.Equal(ResourceSearchStatus.Found,status);
                ResourceSearch.Find([node],Worker,node.Type,node.Position,0,null,grid,out var expected);
                Assert.Equal(expected,point);
            }
        }
        Assert.NotNull(result); Assert.True(total>5);
    }

    [Fact]
    public void UnreachableSearchContinuesBeyondTheOldRestartLimit()
    {
        var grid=WalkabilityGrid.OpenFlat(100);
        grid.SetBlocked(0,0,1,100);
        var workspace=new ResourceSearchWorkspace();
        var worker=Worker with { Position=new(-50,0,0) };
        var node=Source with { Position=new(50,0,0) };
        int total=0; var status=ResourceSearchStatus.Deferred;
        for(int i=0;i<100 && status==ResourceSearchStatus.Deferred;i++)
        {
            Assert.Null(ResourceSearch.Find([node],worker,node.Type,node.Position,0,null,grid,out _,
                out status,out int visits,maxVisits:4000,workspace:workspace));
            Assert.InRange(visits,0,4000); total+=visits;
        }
        Assert.Equal(ResourceSearchStatus.Unreachable,status);
        Assert.True(total>40_000,$"visited={total}");
    }

    [Fact]
    public void ResumingReevaluatesPenaltyOfAlreadyReachedGoals()
    {
        var grid=WalkabilityGrid.OpenFlat(32);
        var worker=Worker with { Position=SimVec3.Zero };
        var a=Source with { Position=new(3,0,0) };
        var b=Source with { ResourceId=2,Position=new(20,0,0) };
        var workspace=new ResourceSearchWorkspace();
        Assert.Null(ResourceSearch.Find([a,b],worker,a.Type,SimVec3.Zero,float.PositiveInfinity,null,grid,out _,
            out var status,out _,maxVisits:10,penalty:p=>p.X<10?1000:0,workspace:workspace));
        Assert.Equal(ResourceSearchStatus.Deferred,status);
        var result=ResourceSearch.Find([a,b],worker,a.Type,SimVec3.Zero,float.PositiveInfinity,null,grid,out _,
            out status,out _,maxVisits:1000,penalty:p=>p.X>10?1000:0,workspace:workspace);
        Assert.Equal(a,result); Assert.Equal(ResourceSearchStatus.Found,status);
    }

    [Fact]
    public void NewObstacleInvalidatesAPendingSearch()
    {
        var grid=WalkabilityGrid.OpenFlat(32);
        var workspace=new ResourceSearchWorkspace();
        var node=Source;
        ResourceSearch.Find([node],Worker,node.Type,node.Position,0,null,grid,out _,out _,out _,maxVisits:2,workspace:workspace);
        grid.SetBlocked(10,0,5,5);
        var result=ResourceSearch.Find([node],Worker,node.Type,node.Position,0,null,grid,out _,out var status,out _,workspace:workspace);
        Assert.Null(result); Assert.Equal(ResourceSearchStatus.Unreachable,status);
    }
}
