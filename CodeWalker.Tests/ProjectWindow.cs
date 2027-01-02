using System.Collections.Concurrent;
using System.ComponentModel;
using System.Numerics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using CodeWalker.GameFiles;
using CodeWalker.Project;
using CodeWalker.Project.Panels;

namespace CodeWalker.Tests;

/// <summary>A project window that isn't shown, with a cache without any game files. Message boxes are answered with Yes or OK, unless told otherwise.</summary>
public sealed class ProjectWindow : IDisposable
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly GameFileCache? originalInstance = GameFileCache.Instance;
    private readonly CancellationTokenSource stop = new();
    private readonly List<string> messages = [];
    private readonly Thread answers;

    public ProjectForm Form { get; }
    public ProjectExplorerPanel Explorer { get; }
    public TreeView Tree { get; }
    public string Folder { get; } = Directory.CreateTempSubdirectory("ProjectWindow").FullName;

    /// <summary>The button to click in message boxes: 6 = Yes, 7 = No.</summary>
    public int Answer { get; set; } = 6;

    /// <summary>A desktop that is never shown, so the message boxes don't pop up on the screen of whoever runs the tests.</summary>
    private static readonly nint hiddenDesktop = CreateHiddenDesktop();

    private static nint CreateHiddenDesktop()
    {
        var desktop = CreateDesktop($"CodeWalker.Tests.{Environment.ProcessId}", 0, 0, 0, 0x10000000, 0); //GENERIC_ALL
        return desktop != 0 ? desktop : throw new Win32Exception();
    }

    /// <summary>Has to be called before the thread has any windows.</summary>
    private static void UseHiddenDesktop()
    {
        if (!SetThreadDesktop(hiddenDesktop)) throw new Win32Exception();
    }

    private ProjectWindow()
    {
        var thread = GetCurrentThreadId();
        answers = new Thread(() => AnswerMessages(thread)) { IsBackground = true };
        answers.Start();

        var cache = new GameFileCache(1024 * 1024, 60, Folder, false, "", false, "", _ => { });
        cache.Init([]);
        cache.YmapHierarchyDict = []; //these are filled from the files of the game
        foreach (var name in new[] { "YmapDict", "AllYmapsDict" }) typeof(GameFileCache).GetProperty(name)!.SetValue(cache, new Dictionary<uint, RpfFileEntry>());
        var world = new WorldForm();
        typeof(WorldForm).GetField("<GameFileCache>k__BackingField", Any)!.SetValue(world, cache);
        Form = new ProjectForm(world);
        Form.NewProject();
        Explorer = Get<ProjectExplorerPanel>(Form, "ProjectExplorer");
        Tree = Get<TreeView>(Explorer, "ProjectTreeView");
        _ = Tree.Handle;
    }

    /// <summary>Runs a test on a thread that can have windows.</summary>
    public static void Run(Action<ProjectWindow> test)
    {
        ExceptionDispatchInfo? error = null;
        var done = new ManualResetEventSlim();
        windowWork.Value.Add(() =>
        {
            try
            {
                using var window = new ProjectWindow();
                test(window);
            }
            catch (Exception ex)
            {
                error = ExceptionDispatchInfo.Capture((ex as TargetInvocationException)?.InnerException ?? ex);
            }
            done.Set();
        });
        Assert.True(done.Wait(TimeSpan.FromMinutes(1)), "The test is waiting for something, or the one before it still is.");
        error?.Throw();
    }

    private static readonly Lazy<BlockingCollection<Action>> windowWork = new(StartWindowThread); //the thread uses static fields, so they have to be set before it starts
    private static ThreadStart? windowThread; //kept here so it isn't collected while the thread runs it

    /// <summary>
    /// Starts the thread all tests run on, with its windows on the hidden desktop. .NET makes its own threads STA before
    /// they run any code, which creates a window, and then it's too late to change the desktop. So Windows starts this one.
    /// It's shared because ProjectForm takes 2 seconds longer to open on each new thread after the first few.
    /// </summary>
    private static BlockingCollection<Action> StartWindowThread()
    {
        var work = new BlockingCollection<Action>();
        Exception? error = null;
        using var started = new ManualResetEventSlim();
        windowThread = () =>
        {
            try
            {
                UseHiddenDesktop();
                Thread.CurrentThread.IsBackground = true;
                Thread.CurrentThread.SetApartmentState(ApartmentState.STA);
            }
            catch (Exception ex)
            {
                error = ex;
            }
            started.Set();
            if (error != null) return;
            foreach (var action in work.GetConsumingEnumerable()) action();
        };
        var thread = CreateThread(0, 0, Marshal.GetFunctionPointerForDelegate(windowThread), 0, 0, out _);
        if (thread == 0) throw new Win32Exception();
        CloseHandle(thread);
        started.Wait();
        return error == null ? work : throw error;
    }

    /// <summary>Starts something on the window thread, and handles window messages until it's done.</summary>
    public static void Wait(Func<Task> start)
    {
        var context = new WindowsFormsSynchronizationContext(); //not disposed, as that disposes what the other ones on this thread use too
        SynchronizationContext.SetSynchronizationContext(context);
        var task = start();
        while (!task.IsCompleted)
        {
            Application.DoEvents();
            SynchronizationContext.SetSynchronizationContext(context); //DoEvents removes it
            Thread.Sleep(1);
        }
        task.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        stop.Cancel();
        answers.Join();
        Form.CurrentProjectFile = null; //so it doesn't ask to save
        Form.Dispose();
        Form.WorldForm?.Dispose();
        GameFileCache.Instance = originalInstance;
        Directory.Delete(Folder, true);
    }

    public static T Get<T>(object obj, string name) =>
        (T)(obj.GetType().GetField(name, Any)?.GetValue(obj) ?? obj.GetType().GetProperty(name, Any)!.GetValue(obj))!;

    public static void Call(object obj, string name, params object?[] args) =>
        obj.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);

    /// <summary>The messages since the last time.</summary>
    public string[] TakeMessages()
    {
        lock (messages)
        {
            var result = messages.ToArray();
            messages.Clear();
            return result;
        }
    }

    public YmapFile AddYmap(string name, int entities, params int[] parents) => AddToProject(CreateYmap(name, entities, parents));

    public YmapFile AddToProject(YmapFile ymap)
    {
        Form.CurrentProjectFile.AddYmapFile(ymap);
        ymap.HasChanged = false;
        Explorer.LoadProjectTree(Form.CurrentProjectFile);
        Form.SetProjectItem(ymap);
        return ymap;
    }

    public static YmapFile CreateYmap(string name, int entities, params int[] parents)
    {
        var hash = JenkHash.GenHash(name);
        var ymap = new YmapFile { Name = $"{name}.ymap", Loaded = true, RpfFileEntry = new RpfResourceFileEntry { Name =
            $"{name}.ymap", ShortNameHash = hash } };
        ymap._CMapData.name = hash;
        for (int i = 0; i < entities; i++)
        {
            var def = new CEntityDef
            {
                parentIndex = -1, rotation = new Vector4(0, 0, 0, 1), position = new Vector3(i, 0, 0), scaleXY = 1, scaleZ = 1, lodDist = 100 + i,
                lodLevel = parents.Contains(i) ? rage__eLodType.LODTYPES_DEPTH_LOD : rage__eLodType.LODTYPES_DEPTH_HD,
            };
            ymap.AddEntity(new YmapEntityDef(ymap, i, ref def));
        }
        for (int i = 0; i < parents.Length; i++)
        {
            if (parents[i] >= 0) ymap.AllEntities![i].SetLodParent(ymap.AllEntities[parents[i]]);
        }
        ymap.HasChanged = false;
        return ymap;
    }

    private void AnswerMessages(uint thread)
    {
        UseHiddenDesktop(); //messages can't be sent to windows on another desktop
        while (!stop.IsCancellationRequested)
        {
            EnumThreadWindows(thread, (window, _) =>
            {
                var text = new StringBuilder(4000);
                if (GetClassName(window, text, text.Capacity) == 0 || text.ToString() != "#32770") return true;
                GetWindowText(GetDlgItem(window, 0xFFFF), text, text.Capacity);
                var button = GetDlgItem(window, Answer) != 0 ? Answer : (GetDlgItem(window, 1) != 0 && Answer == 6) ? 1 : 2;
                if (text.Length == 0) return true; //it isn't there completely yet
                lock (messages) messages.Add(text.ToString());
                SendMessage(window, 0x111, button, 0); //WM_COMMAND, returns when the box is closing
                return true;
            }, 0);
            Thread.Sleep(20);
        }
    }

    private delegate bool EnumWindow(nint window, nint param);
    [DllImport("kernel32")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32", SetLastError = true)] private static extern nint CreateThread(nint security, nuint stackSize, nint start, nint param, uint flags, out uint id);
    [DllImport("kernel32")] private static extern bool CloseHandle(nint handle);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateDesktop(string name, nint device, nint mode, uint flags, uint access, nint security);
    [DllImport("user32", SetLastError = true)] private static extern bool SetThreadDesktop(nint desktop);
    [DllImport("user32")] private static extern bool EnumThreadWindows(uint thread, EnumWindow callback, nint param);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder text, int length);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint window, StringBuilder text, int length);
    [DllImport("user32")] private static extern nint GetDlgItem(nint window, int id);
    [DllImport("user32")] private static extern nint SendMessage(nint window, uint message, nint w, nint l);
}
