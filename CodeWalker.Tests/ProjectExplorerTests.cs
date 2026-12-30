using System.Windows.Forms;
using CodeWalker.GameFiles;

namespace CodeWalker.Tests;

/// <summary>The tree of the project window, which is only updated where something changed.</summary>
public class ProjectExplorerTests
{
    /// <summary>The whole tree as text, also the nodes that are only added to the view when their parent is opened.</summary>
    private static string Dump(ProjectWindow window)
    {
        string Node(TreeNode node)
        {
            ProjectWindow.Call(window.Explorer, "LoadDeferredTreeNodes", node);
            return $"{node.Name}:{node.Text}:{node.Tag?.GetHashCode()}({string.Join("|", node.Nodes.Cast<TreeNode>().Select(Node))})";
        }
        return string.Join("|", window.Tree.Nodes.Cast<TreeNode>().Select(Node));
    }

    /// <summary>The tree has to be the same as when it's loaded again.</summary>
    private static void AssertUpToDate(ProjectWindow window)
    {
        var updated = Dump(window);
        window.Explorer.LoadProjectTree(window.Form.CurrentProjectFile);
        Assert.Equal(Dump(window), updated);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(50)] //enough to only load them when the node is opened
    public void New_items_are_added_to_the_tree(int entities) => ProjectWindow.Run(window =>
    {
        window.AddYmap("other", 30);
        var ymap = window.AddYmap("test", entities);

        for (int i = 1; i <= 2; i++)
        {
            window.Form.SetProjectItem(ymap);
            var entity = window.Form.NewEntity();
            Assert.Same(entity, ymap.AllEntities![^1]);
            Assert.Same(entity, window.Tree.SelectedNode?.Tag);
            Assert.Equal($"Entities ({entities + i})", window.Tree.SelectedNode!.Parent!.Text);
            Assert.Equal(entities + i, window.Tree.SelectedNode.Parent.Nodes.Count);
            Assert.StartsWith("*", window.Explorer.FindYmapTreeNode(ymap).Text);

            window.Form.SetProjectItem(ymap);
            Assert.Same(window.Form.NewCarGen(), window.Tree.SelectedNode?.Tag);
            window.Form.SetProjectItem(ymap);
            Assert.Same(window.Form.NewBoxOccluder(), window.Tree.SelectedNode?.Tag);
            window.Form.SetProjectItem(ymap);
            Assert.Same(window.Form.NewLodLight(), window.Tree.SelectedNode?.Tag);
        }

        AssertUpToDate(window);
    });

    [Fact]
    public void Sections_are_loaded_when_they_are_opened_or_searched() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 500);
        var section = window.Explorer.FindYmapTreeNode(ymap).Nodes.Cast<TreeNode>().Single(n => n.Name == "Entities");
        Assert.Single(section.Nodes);

        section.Expand();
        Assert.Equal(ymap.AllEntities!, section.Nodes.Cast<TreeNode>().Select(n => n.Tag));

        window.Explorer.LoadProjectTree(window.Form.CurrentProjectFile);
        Assert.Same(ymap.AllEntities![321], window.Explorer.FindEntityTreeNode(ymap.AllEntities[321]).Tag);
    });

    [Fact]
    public void Deleted_entities_leave_the_tree() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 40);
        var entity = ymap.AllEntities![7];

        window.Form.SetProjectItem(entity);
        window.Form.DeleteEntity();

        Assert.Equal(39, ymap.AllEntities!.Length);
        Assert.DoesNotContain(entity, ymap.AllEntities);
        AssertUpToDate(window);
    });

    [Fact]
    public void Deleting_a_LOD_parent_asks_first() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 4, -1, 0, 0, -1);
        var (parent, child) = (ymap.AllEntities![0], ymap.AllEntities[1]);

        window.Answer = 7;
        window.Form.SetProjectItem(parent);
        window.Form.DeleteEntity();
        Assert.Contains("2 LOD children", Assert.Single(window.TakeMessages()));
        Assert.Equal(4, ymap.AllEntities!.Length);
        Assert.Same(parent, child.Parent);

        window.Answer = 6;
        window.Form.DeleteEntity();
        Assert.Equal([-1, -1, -1], ymap.AllEntities!.Select(e => e._CEntityDef.parentIndex));
        Assert.Null(child.Parent);
        AssertUpToDate(window);
    });
}
