using System.Windows.Forms;

namespace CodeWalker.Tests;

/// <summary>
/// The window that lists the errors of a bulk import or export, created without showing it.
/// </summary>
public class ErrorListFormTests
{
    private static T Find<T>(Form form, string name) where T : Control =>
        Assert.IsType<T>(Assert.Single(form.Controls.Find(name, true)));

    [Fact]
    public void Long_list_scrolls_and_keeps_the_buttons_in_the_window()
    {
        var errors = Enumerable.Range(0, 5000).Select(i => $@"C:\some\folder\file{i}.ydr").ToArray();
        using var few = new ErrorListForm("Errors:", errors.Take(1));
        using var many = new ErrorListForm("Errors:", errors);
        var textBox = Find<TextBox>(many, "ErrorsTextBox");
        var close = Find<Button>(many, "CloseButton");

        Assert.Equal(few.Size, many.Size);
        Assert.Equal(errors, textBox.Lines);
        Assert.Equal(ScrollBars.Both, textBox.ScrollBars);
        Assert.True(textBox.Height > 100);
        var bounds = close.Bounds;
        bounds.Offset(close.Parent!.Location);
        Assert.True(many.ClientRectangle.Contains(bounds));
        Assert.True(bounds.Top >= textBox.Bottom);
        Assert.Same(close, many.CancelButton);
    }

    [Fact]
    public void Line_breaks_within_an_error_are_kept()
    {
        using var form = new ErrorListForm("Errors:", ["a:\nreason", "b"]);

        Assert.Equal(["a:", "reason", "b"], Find<TextBox>(form, "ErrorsTextBox").Lines);
    }
}
