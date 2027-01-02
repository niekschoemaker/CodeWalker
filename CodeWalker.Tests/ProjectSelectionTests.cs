using System.Windows.Forms;
using CodeWalker.GameFiles;
using CodeWalker.Project.Panels;

namespace CodeWalker.Tests;

/// <summary>What the project window has selected, after selecting something in the tree or the world.</summary>
public class ProjectSelectionTests
{
    /// <summary>Selects a car generator that isn't in the project, so nothing in the tree replaces the selection.</summary>
    private static void AssertWorldSelectionReplaces(ProjectWindow window, object item, string field)
    {
        window.AddYmap("test", 1);
        window.Form.SetProjectItem(item);
        Assert.Same(item, ProjectWindow.Get<object?>(window.Form, field));

        var cargen = new YmapCarGen(ProjectWindow.CreateYmap("other", 0), new CCarGen());
        window.Form.OnWorldSelectionChanged(new MapSelection { CarGenerator = cargen });

        Assert.Same(cargen, ProjectWindow.Get<object?>(window.Form, "CurrentCarGen"));
        Assert.Null(typeof(Project.ProjectForm).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window.Form));
        Assert.IsType<EditYmapCarGenPanel>(window.Form.PreviewPanel);
    }

    [Fact]
    public void World_selection_replaces_an_MLO_entity() => ProjectWindow.Run(window =>
    {
        var def = new CEntityDef();
        AssertWorldSelectionReplaces(window, new MCEntityDef(ref def, null!), "CurrentMloEntity");
    });

    [Fact]
    public void World_selection_replaces_an_audio_interior() => ProjectWindow.Run(window =>
        AssertWorldSelectionReplaces(window, new Dat151InteriorSettings(new RelFile()), "CurrentAudioInterior"));

    [Fact]
    public void World_selection_replaces_an_audio_interior_room() => ProjectWindow.Run(window =>
        AssertWorldSelectionReplaces(window, new Dat151InteriorRoom(new RelFile()), "CurrentAudioInteriorRoom"));

    [Fact]
    public void Selecting_the_same_grass_batch_again_keeps_it_selected() => ProjectWindow.Run(window =>
    {
        var ymap = ProjectWindow.CreateYmap("test", 0);
        var batch = new YmapGrassInstanceBatch { Ymap = ymap };
        ymap.GrassInstanceBatches = [batch];
        window.AddToProject(ymap);

        for (int i = 0; i < 2; i++)
        {
            window.Explorer.TrySelectGrassBatchTreeNode(batch);
            Assert.Same(batch, window.Tree.SelectedNode?.Tag);
            Assert.Same(batch, ProjectWindow.Get<object?>(window.Form, "CurrentGrassBatch"));
        }
    });

    [Fact]
    public void The_most_specific_item_of_a_selection_is_used()
    {
        var geometry = new BoundGeometry();
        var selection = new MapSelection { EntityDef = new YmapEntityDef(), CollisionBounds = geometry };
        Assert.Same(geometry, selection.GetItem().Value);
        selection = selection with { CollisionPoly = new BoundPolygonSphere() };
        Assert.Same(selection.CollisionPoly, selection.GetItem().Value);
        selection = selection with { CollisionVertex = new BoundVertex(geometry, 0) };
        Assert.Same(selection.CollisionVertex, selection.GetItem().Value);

        Assert.Null(new MapSelection().GetItem().Value);
        Assert.Null(new MapSelection { GrassBatch = new YmapGrassInstanceBatch() }.GetItem().Value);
    }

    [Fact]
    public void Objects_are_added_and_deleted_by_their_type() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 1);
        var cargen = Assert.IsType<YmapCarGen>(window.Form.NewObject(new MapSelection { CarGenerator = new YmapCarGen(ymap, new CCarGen()) }));
        Assert.Equal([cargen], ymap.CarGenerators);

        window.Form.DeleteObject(new MapSelection { CarGenerator = cargen });
        Assert.Empty(ymap.CarGenerators ?? []);
        window.Form.DeleteObject(new MapSelection { EntityDef = ymap.AllEntities![0] });
        Assert.Empty(ymap.AllEntities ?? []);
        Assert.Null(window.Form.NewObject(new MapSelection()));
    });

    [Fact]
    public void Copying_a_collision_vertex_copies_its_poly() => ProjectWindow.Run(window =>
    {
        var ymap = window.AddYmap("test", 1);
        //an entity is easier to make than a poly, and is also what's left without the vertex
        var copy = window.Form.NewObject(new MapSelection { CollisionVertex = new BoundVertex(new BoundGeometry(), 0), EntityDef = ymap.AllEntities![0] });
        Assert.Same(ymap.AllEntities[^1], Assert.IsType<YmapEntityDef>(copy));
    });
}
