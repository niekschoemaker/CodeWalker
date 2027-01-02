using System.Windows.Forms;
using CodeWalker.GameFiles;
using CodeWalker.Project.Panels;

namespace CodeWalker.Tests;

/// <summary>The LOD hierarchy editor, used through its buttons.</summary>
public class LodHierarchyPanelTests
{
    private static EditYmapLodHierarchyPanel Open(ProjectWindow window, YmapFile ymap)
    {
        var panel = new EditYmapLodHierarchyPanel(window.Form);
        panel.SetYmap(ymap);
        return panel;
    }

    /// <summary>Selects entities the way clicking them in the graph does.</summary>
    private static void Select(EditYmapLodHierarchyPanel panel, params YmapEntityDef[] entities)
    {
        var graph = ProjectWindow.Get<LodHierarchyGraphControl>(panel, "GraphView");
        ProjectWindow.Call(graph, "SetData", ProjectWindow.Get<List<YmapFile>>(panel, "CurrentYmaps"), ProjectWindow.Get<HashSet<YmapEntityDef>>(panel, "CurrentEntities"),
            ProjectWindow.Get<Dictionary<YmapEntityDef, List<YmapEntityDef>>>(panel, "ChildMap"), new HashSet<YmapFile>(), entities, true, true);
        Assert.Equal(entities.ToHashSet(), graph.SelectedEntities.ToHashSet());
    }

    private static void Click(EditYmapLodHierarchyPanel panel, string button) => ProjectWindow.Call(panel,
        $"{button}Button_Click", null, EventArgs.Empty);

    private static int[] Parents(YmapFile ymap) => [.. ymap.AllEntities!.Select(e => e._CEntityDef.parentIndex)];
    private static uint[] ChildCounts(YmapFile ymap) => [.. ymap.AllEntities!.Select(e => e._CEntityDef.numChildren)];

    [Fact]
    public void Parents_can_be_changed() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 4, -1, -1, 0, 0);
        ymap.AllEntities![1]._CEntityDef.lodLevel = rage__eLodType.LODTYPES_DEPTH_LOD;
        using var panel = Open(window, ymap);

        Select(panel, ymap.AllEntities[1]);
        Click(panel, "MarkParent");
        Select(panel, ymap.AllEntities[2], ymap.AllEntities[3]);
        Click(panel, "SetParent");

        Assert.Empty(window.TakeMessages());
        Assert.Equal([-1, -1, 1, 1], Parents(ymap));
        Assert.Equal([0, 2, 0, 0], ChildCounts(ymap));
        Assert.True(ymap.HasChanged);
        Assert.StartsWith("*", window.Explorer.FindYmapTreeNode(ymap).Text);

        Select(panel, ymap.AllEntities[2]);
        Click(panel, "UnlinkParent");
        Assert.Contains("Unlink", Assert.Single(window.TakeMessages()));
        Assert.Equal([-1, -1, -1, 1], Parents(ymap));
        Assert.Equal([0, 1, 0, 0], ChildCounts(ymap));
    });

    [Fact]
    public void A_parent_can_not_be_below_its_own_child() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 3, -1, 0, 1);
        using var panel = Open(window, ymap);

        Select(panel, ymap.AllEntities![2]);
        Click(panel, "MarkParent");
        Select(panel, ymap.AllEntities[0]);
        Click(panel, "SetParent");

        Assert.Contains("descendant", Assert.Single(window.TakeMessages()));
        Assert.Equal([-1, 0, 1], Parents(ymap));
        Assert.False(ymap.HasChanged);
    });

    [Fact]
    public void Problems_are_reported_before_anything_changes() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 3); //without a LOD
        using var panel = Open(window, ymap);
        window.Answer = 7;

        Select(panel, ymap.AllEntities![2]);
        Click(panel, "MarkParent");
        Select(panel, ymap.AllEntities[0]);
        Click(panel, "SetParent");

        var message = Assert.Single(window.TakeMessages());
        Assert.Contains("lod level is not below", message);
        Assert.Contains("before the parent's index", message);
        Assert.Equal([-1, -1, -1], Parents(ymap));
        Assert.False(ymap.HasChanged);
    });

    [Fact]
    public void Parents_in_another_ymap_make_it_the_parent_ymap() => ProjectWindow.Run(window =>
    {
        var lods = window.AddYmap("test_lod", 2, -1, 0);
        var ymap = window.AddYmap("test", 2);
        using var panel = Open(window, ymap);
        ProjectWindow.Get<Dictionary<uint, YmapFile>>(panel, "LoadedYmaps")[lods._CMapData.name] = lods;

        panel.SetYmap(lods);
        ProjectWindow.Call(panel, "SetParentForEntities", ymap.AllEntities, lods.AllEntities![0]);

        Assert.Contains("Set the parent of test.ymap to test_lod.ymap", Assert.Single(window.TakeMessages()));
        Assert.Equal((uint)lods._CMapData.name, (uint)ymap._CMapData.parent);
        Assert.All(ymap.AllEntities!, e => Assert.Same(lods.AllEntities[0], e.Parent));
        Assert.All(ymap.AllEntities!, e => Assert.True(e.LodInParentYmap));
        Assert.Equal(3u, lods.AllEntities[0]._CEntityDef.numChildren);
        Assert.Equal([lods, ymap], ProjectWindow.Get<List<YmapFile>>(panel, "CurrentYmaps"));
    });

    [Theory]
    [InlineData(false, new[] { -1, -1, -1 })] //the children stay, without a parent
    [InlineData(true, new[] { -1 })]
    public void Entities_can_be_deleted_with_their_children(bool withChildren, int[] left) => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 4, -1, 0, 0, -1);
        using var panel = Open(window, ymap);
        ProjectWindow.Get<CheckBox>(panel, "DeleteChildrenCheckBox").Checked = withChildren;

        Select(panel, ymap.AllEntities![0]);
        Click(panel, "DeleteEntity");

        Assert.Contains("Delete entity", Assert.Single(window.TakeMessages()));
        Assert.Equal(left, Parents(ymap));
        Assert.Equal(Enumerable.Range(0, left.Length), ymap.AllEntities!.Select(e => e.Index));
    });

    [Fact]
    public void Wrong_child_counts_are_corrected() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 4, -1, 0, 0, -1);
        ymap.AllEntities![0]._CEntityDef.numChildren = 9;
        ymap.AllEntities[3]._CEntityDef.numChildren = 1;
        using var panel = Open(window, ymap);

        Click(panel, "Recalc");

        Assert.Equal([2, 0, 0, 0], ChildCounts(ymap));
        Assert.Equal(102, ymap.AllEntities[0]._CEntityDef.childLodDist);
        Assert.Contains("Updated 2 entities", window.TakeMessages()[^1]);
    });

    [Fact]
    public void Changing_a_ymap_adds_it_to_the_project() => ProjectWindow.Run(window =>
    {
        var ymap = ProjectWindow.CreateYmap("test", 2, -1, 0);
        using var panel = Open(window, ymap);
        Select(panel, ymap.AllEntities![1]);

        window.Answer = 7;
        ProjectWindow.Call(window.Form, "AddYmapsForEditing", new List<YmapFile> { ymap });
        Assert.DoesNotContain(ymap, window.Form.CurrentProjectFile.YmapFiles);

        window.Answer = 6;
        Click(panel, "UnlinkParent");
        Assert.Contains(ymap, window.Form.CurrentProjectFile.YmapFiles);
        Assert.Equal([-1, -1], Parents(ymap));
    });
}
