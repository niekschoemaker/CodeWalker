using System.Numerics;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>LOD parents of ymap entities, which are saved as an index in the same ymap or the parent ymap.</summary>
public class YmapLodTests
{
    private static YmapFile CreateYmap(string name, params int[] parents)
    {
        var ymap = new YmapFile { Name = name };
        ymap._CMapData.name = JenkHash.GenHash(name);
        for (int i = 0; i < parents.Length; i++)
        {
            var def = new CEntityDef { parentIndex = -1, rotation = Quaternion.Identity.ToVector4(), position = new(i, 0, 0), scaleXY = 1, scaleZ = 1 };
            ymap.AddEntity(new YmapEntityDef(ymap, i, ref def));
        }
        for (int i = 0; i < parents.Length; i++)
        {
            if (parents[i] >= 0) ymap.AllEntities![i].SetLodParent(ymap.AllEntities[parents[i]]);
        }
        return ymap;
    }

    private static int[] Parents(YmapFile ymap) => [.. ymap.AllEntities!.Select(e => e._CEntityDef.parentIndex)];
    private static uint[] ChildCounts(YmapFile ymap) => [.. ymap.AllEntities!.Select(e => e._CEntityDef.numChildren)];

    [Fact]
    public void Removing_an_entity_updates_the_parent_indexes_of_the_others()
    {
        var ymap = CreateYmap("a", -1, -1, 1, 1);
        Assert.Equal([0, 2, 0, 0], ChildCounts(ymap));

        Assert.True(ymap.RemoveEntity(ymap.AllEntities![0]));

        Assert.Equal([-1, 0, 0], Parents(ymap));
        Assert.Equal([0, 1, 2], ymap.AllEntities!.Select(e => e.Index));
        Assert.True(ymap.HasChanged);
    }

    [Fact]
    public void Removing_a_parent_keeps_its_children()
    {
        var ymap = CreateYmap("a", -1, 0, 1, 1);
        var children = ymap.AllEntities![2..];

        Assert.True(ymap.RemoveEntity(ymap.AllEntities[1]));

        Assert.Equal([-1, -1, -1], Parents(ymap));
        Assert.Equal([0, 0, 0], ChildCounts(ymap));
        Assert.All(children, c => Assert.Null(c.Parent));
        Assert.All(children, c => Assert.Contains(c, ymap.RootEntities!));
    }

    [Fact]
    public void Removing_an_entity_that_is_not_in_the_ymap_changes_nothing()
    {
        var ymap = CreateYmap("a", -1, 0);
        Assert.False(ymap.RemoveEntity(CreateYmap("b", -1).AllEntities![0]));
        Assert.Equal([-1, 0], Parents(ymap));
    }

    [Fact]
    public void Parents_can_be_in_the_parent_ymap()
    {
        var parent = CreateYmap("lod", -1, -1);
        var child = CreateYmap("hd", -1);
        var ent = child.AllEntities![0];

        ent.SetLodParent(parent.AllEntities![1]);
        Assert.True(ent.LodInParentYmap);
        Assert.Equal(1, ent._CEntityDef.parentIndex);
        Assert.Equal([0, 1], ChildCounts(parent));

        // the index is of the other ymap, and has to follow the changes there
        Assert.True(parent.RemoveEntity(parent.AllEntities[0]));
        Assert.Equal(0, ent._CEntityDef.parentIndex);
        Assert.True(child.HasChanged);

        ent.SetLodParent(null);
        Assert.False(ent.LodInParentYmap);
        Assert.Equal(-1, ent._CEntityDef.parentIndex);
        Assert.Equal([0], ChildCounts(parent));
    }

    [Fact]
    public void An_entity_can_not_be_below_itself()
    {
        var ymap = CreateYmap("a", -1, 0, 1);
        var ents = ymap.AllEntities!;
        Assert.Throws<ArgumentException>(() => ents[0].SetLodParent(ents[2]));
        Assert.Throws<ArgumentException>(() => ents[0].SetLodParent(ents[0]));
        Assert.Equal([-1, 0, 1], Parents(ymap));
    }
}
