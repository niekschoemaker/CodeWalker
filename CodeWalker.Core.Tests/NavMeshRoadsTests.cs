using System.Numerics;
using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Core.Tests;

/// <summary>Which ground the nav mesh generator marks as road.</summary>
public class NavMeshRoadsTests
{
    private static NavMeshRoads Create(int lanesForward, int lanesBackward, bool shortcut = false, YndNodeSpecialType special = YndNodeSpecialType.None)
    {
        var ynd = new YndFile();
        var south = new YndNode { Ynd = ynd, Position = new(100, 100, 10), Special = special };
        var north = new YndNode { Ynd = ynd, Position = new(100, 200, 20), Special = special };
        YndLink Link(YndNode from, YndNode to, int forward, int backward) =>
            new() { Ynd = ynd, Node1 = from, Node2 = to, LaneCountForward = forward, LaneCountBackward = backward, Shortcut = shortcut };
        south.Links = [Link(south, north, lanesForward, lanesBackward)];
        north.Links = [Link(north, south, lanesBackward, lanesForward)];
        ynd.Nodes = [south, north];
        return new NavMeshRoads([ynd]);
    }

    [Theory]
    [InlineData(100, 150, 15, true)]
    [InlineData(105, 150, 15, true)]
    [InlineData(95, 150, 15, true)]
    [InlineData(106, 150, 15, false)] //beside the lane of 5.5 m
    [InlineData(94, 150, 15, false)]
    [InlineData(100, 99, 10, false)] //before the first node
    [InlineData(100, 201, 20, false)]
    [InlineData(100, 150, 18, false)] //on a bridge over it
    [InlineData(100, 110, 11, true)] //it goes up along the way
    [InlineData(100, 110, 15, false)]
    public void Both_directions_are_road(float x, float y, float z, bool expected)
    {
        Assert.Equal(expected, Create(1, 1).IsRoad(new(x, y, z)));
    }

    [Fact]
    public void One_way_roads_are_centered()
    {
        var roads = Create(2, 0);
        Assert.True(roads.IsRoad(new(105, 150, 15)));
        Assert.True(roads.IsRoad(new(95, 150, 15)));
        Assert.False(roads.IsRoad(new(106, 150, 15)));
        Assert.False(roads.IsRoad(new(94, 150, 15)));
    }

    [Fact]
    public void Shortcuts_and_ped_crossings_are_not_roads()
    {
        Assert.False(Create(1, 1, shortcut: true).IsRoad(new(100, 150, 15)));
        Assert.False(Create(1, 1, special: YndNodeSpecialType.PedNodeRoadCrossing).IsRoad(new(100, 150, 15)));
    }
}
