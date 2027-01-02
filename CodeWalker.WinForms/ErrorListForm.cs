using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CodeWalker;

/// <summary>
/// Shows any number of errors in a scrollable, resizable window. A MessageBox grows with its text, so a long
/// list pushes its OK button off the screen.
/// </summary>
public sealed class ErrorListForm : Form
{
    public ErrorListForm(string message, IEnumerable<string> errors)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(760, 420);
        MinimumSize = new Size(360, 220);
        Padding = new Padding(10);
        Text = "Errors - CodeWalker by dexyfex";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowIcon = false;
        ShowInTaskbar = false;

        var messageLabel = new Label
        {
            Name = "MessageLabel",
            Text = message,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(0, 0, 0, 8),
            UseMnemonic = false,
        };
        var errorsTextBox = new TextBox
        {
            Name = "ErrorsTextBox",
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            // a TextBox only breaks lines at \r\n
            Text = string.Join("\r\n", errors).ReplaceLineEndings("\r\n"),
        };
        var closeButton = new Button { Name = "CloseButton", Text = "Close", AutoSize = true, DialogResult = DialogResult.OK };
        var copyButton = new Button { Name = "CopyButton", Text = "Copy all", AutoSize = true };
        copyButton.Click += (_, _) => CopyToClipboard($"{message.ReplaceLineEndings("\r\n")}\r\n{errorsTextBox.Text}");
        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 0, 0),
            Controls = { closeButton, copyButton },
        };

        // docked from the last control to the first, so the text box gets what the others leave
        Controls.Add(errorsTextBox);
        Controls.Add(messageLabel);
        Controls.Add(buttonPanel);
        AcceptButton = closeButton;
        CancelButton = closeButton;
        ActiveControl = closeButton;
        ResumeLayout(true);
    }

    private void CopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (ExternalException ex)
        {
            // another program has the clipboard open
            MessageBox.Show(this, $"Unable to copy to the clipboard:\n{ex.Message}");
        }
    }
}
