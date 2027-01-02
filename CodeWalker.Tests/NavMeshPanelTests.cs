using System.Windows.Forms;
using CodeWalker.Project.Panels;
using CodeWalker.World;

namespace CodeWalker.Tests;

/// <summary>What the panel to generate nav meshes refuses. The generator itself is tested in CodeWalker.Core.Tests.</summary>
public class NavMeshPanelTests
{
    private static void Generate(GenerateNavMeshPanel panel, string min, string max)
    {
        ProjectWindow.Get<TextBox>(panel, "MinTextBox").Text = min;
        ProjectWindow.Get<TextBox>(panel, "MaxTextBox").Text = max;
        ProjectWindow.Call(panel, "GenerateButton_Click", null, EventArgs.Empty);
    }

    [Fact]
    public void Nothing_starts_without_an_area_or_a_folder() => ProjectWindow.Run(window =>
    {
        using var panel = new GenerateNavMeshPanel(window.Form);
        Generate(panel, "0, 0", "10, 10");
        Assert.Contains("wait until the world view", Assert.Single(window.TakeMessages()));

        var space = ProjectWindow.Get<Space>(window.Form.WorldForm, "space");
        space.NavGrid = new SpaceNavGrid();
        space.Inited = true;
        window.Form.GameFileCache.IsInited = true;

        Generate(panel, "10, 10", "10, 50");
        Assert.Contains("No valid area", Assert.Single(window.TakeMessages()));
        Generate(panel, "8000, 0", "9001, 10");
        Assert.Contains("between -6000 and 9000", Assert.Single(window.TakeMessages()));
        Generate(panel, "0, 0", "10, 10");
        Assert.Contains("save the current project first", Assert.Single(window.TakeMessages()));

        window.Form.CurrentProjectFile.Filepath = Path.Combine(window.Folder, "test.cwproj");
        window.Answer = 7;
        Generate(panel, "-5000, -5000", "5000, 5000");
        Assert.Contains("can take a while", Assert.Single(window.TakeMessages()));

        Assert.Empty(window.Form.CurrentProjectFile.YnvFiles);
        Assert.Empty(Directory.GetFileSystemEntries(window.Folder));
    });
}
