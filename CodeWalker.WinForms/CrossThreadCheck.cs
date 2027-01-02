using System;
using System.Windows.Forms;

namespace CodeWalker;

public static class CrossThreadCheck
{
    /// <summary>
    /// Makes using a control from the wrong thread throw when CODEWALKER_CHECK_CROSS_THREAD_CALLS is 1, which the
    /// launchSettings.json profiles set. WinForms only does that by itself when a debugger is attached at startup.
    /// </summary>
    public static void EnableIfRequested()
    {
        if (Environment.GetEnvironmentVariable("CODEWALKER_CHECK_CROSS_THREAD_CALLS") == "1")
        {
            Control.CheckForIllegalCrossThreadCalls = true;
        }
    }
}
