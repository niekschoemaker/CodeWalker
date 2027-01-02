using System.Windows.Forms;
using CodeWalker.GameFiles;
using CodeWalker.Project;

namespace CodeWalker.Tests;

/// <summary>
/// Opening files in the project window that can't be loaded: escrowed ones are expected, others are errors.
/// </summary>
public class OpenFilesTests
{
    private static string Write(ProjectWindow window, string name, ReadOnlySpan<byte> data)
    {
        var path = Path.Combine(window.Folder, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>Opens the files, and returns the message and lines of the error window if there was one.</summary>
    private static (string Message, string[] Errors)? Open(ProjectWindow window, params string[] files) =>
        WaitForErrors(() => window.Form.OpenFilesAsync(files));

    private static (string Message, string[] Errors)? WaitForErrors(Func<Task> open)
    {
        (string, string[])? result = null;
        using var timer = new System.Windows.Forms.Timer { Interval = 20 };
        timer.Tick += (_, _) =>
        {
            if (Application.OpenForms.OfType<ErrorListForm>().FirstOrDefault() is not { } form) return;
            result = (form.Controls.Find("MessageLabel", true)[0].Text, ((TextBox)form.Controls.Find("ErrorsTextBox", true)[0]).Lines);
            form.Close();
        };
        timer.Start();
        ProjectWindow.Wait(open);
        return result;
    }

    [Fact]
    public void Escrowed_files_are_skipped_with_one_message_but_their_names_are_known() => ProjectWindow.Run(window =>
    {
        var name = $"escrowed_{Guid.NewGuid():N}";
        var ydr = Write(window, $"{name}.ydr", "FXAP\x01\0\0\0"u8);
        var ydd = Write(window, $"{name}_2.ydd", "FXAP\x01\0\0\0"u8);
        var script = Write(window, "client.lua", "FXAP\x01\0\0\0"u8); //never opened, so not skipped either

        Assert.Null(Open(window, ydr, ydd, script));

        Assert.Equal(["2 escrowed files were skipped."], window.TakeMessages());
        Assert.Empty(window.Form.CurrentProjectFile.YdrFiles);
        Assert.Empty(window.Form.CurrentProjectFile.YddFiles);
        Assert.Equal(name, JenkIndex.TryGetString(JenkHash.GenHash(name)));
        Assert.Equal($"{name}_2", JenkIndex.TryGetString(JenkHash.GenHash($"{name}_2")));
    });

    [Fact]
    public void Other_errors_are_listed_without_the_escrowed_files() => ProjectWindow.Run(window =>
    {
        var escrowed = Write(window, "escrowed.ydr", "FXAP\x01\0\0\0"u8);
        var broken = Write(window, "broken.ydr", "abc"u8);

        var result = Open(window, escrowed, broken);

        Assert.NotNull(result);
        Assert.StartsWith("1 escrowed file was skipped.", result.Value.Message);
        Assert.Contains("1 of 2 file(s)", result.Value.Message);
        Assert.StartsWith($"{broken}: ", result.Value.Errors[0]);
        Assert.DoesNotContain(result.Value.Errors, e => e.Contains(escrowed));
        Assert.Empty(window.TakeMessages());
    });

    private static string[] WriteYmaps(ProjectWindow window, int count) => [.. Enumerable.Range(0, count).Select(i =>
        Write(window, $"map{i:000}.ymap", ProjectWindow.CreateYmap($"map{i:000}", i + 1).Save()))];

    [Fact]
    public void Many_files_are_all_loaded_and_keep_their_order() => ProjectWindow.Run(window =>
    {
        var files = WriteYmaps(window, 200);
        Assert.Null(Open(window, [.. files, files[0]])); //the same file twice is only added once
        Assert.Null(Open(window, files[1])); //already in the project

        var ymaps = window.Form.CurrentProjectFile!.YmapFiles;
        Assert.Equal(files, ymaps.Select(y => y.FilePath));
        Assert.Equal(Enumerable.Range(1, 200), ymaps.Select(y => y.AllEntities!.Length));
        Assert.All(ymaps, y => Assert.True(y.Loaded));
        Assert.True(window.Form.CurrentProjectFile.HasChanged);
        Assert.DoesNotContain("Opening", window.Form.Text);
    });

    [Fact]
    public void Two_batches_at_once_both_end_up_in_the_project() => ProjectWindow.Run(window =>
    {
        var files = WriteYmaps(window, 100);
        ProjectWindow.Wait(() => Task.WhenAll(window.Form.OpenFilesAsync(files[..50]), window.Form.OpenFilesAsync(files[50..])));
        Assert.Equal(files, window.Form.CurrentProjectFile!.YmapFiles.Select(y => y.FilePath));
    });

    [Fact]
    public void Nothing_is_added_when_the_project_is_closed_while_opening() => ProjectWindow.Run(window =>
    {
        var files = WriteYmaps(window, 100);
        ProjectWindow.Wait(() =>
        {
            var opening = window.Form.OpenFilesAsync(files);
            window.Form.NewProject();
            return opening;
        });
        Assert.Empty(window.Form.CurrentProjectFile!.YmapFiles);

        Assert.Null(Open(window, files)); //opening still works afterwards
        Assert.Equal(100, window.Form.CurrentProjectFile.YmapFiles.Count);
    });

    [Fact]
    public void Opening_a_project_loads_its_files_and_lists_the_missing_ones() => ProjectWindow.Run(window =>
    {
        var files = WriteYmaps(window, 20);
        var project = new ProjectFile { Name = "Test", Filepath = Path.Combine(window.Folder, "test.cwproj"), Filename = "test.cwproj" };
        foreach (var file in files) project.AddYmapFile(file);
        project.Save();
        File.Delete(files[3]);

        var result = WaitForErrors(() => window.Form.OpenProjectAsync(project.Filepath));

        Assert.NotNull(result);
        Assert.Contains("1 of 20 file(s)", result.Value.Message);
        Assert.Contains("map003.ymap: Couldn't find file", Assert.Single(result.Value.Errors));
        var ymaps = window.Form.CurrentProjectFile!.YmapFiles;
        Assert.Equal("Test", window.Form.CurrentProjectFile.Name);
        Assert.Equal(20, ymaps.Count);
        Assert.Equal(19, ymaps.Count(y => y.Loaded));
        Assert.False(window.Form.CurrentProjectFile.HasChanged);
    });
}
