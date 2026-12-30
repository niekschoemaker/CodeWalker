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
        typeof(WorldForm).GetField("gameFileCache", Any)!.SetValue(world, cache);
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
        var thread = new Thread(() =>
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
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromMinutes(1)), "The test is waiting for something.");
        error?.Throw();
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
        var ymap = new YmapFile { Name = name + ".ymap", Loaded = true, RpfFileEntry = new RpfResourceFileEntry { Name = name + ".ymap", ShortNameHash = hash } };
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
    [DllImport("user32")] private static extern bool EnumThreadWindows(uint thread, EnumWindow callback, nint param);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder text, int length);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint window, StringBuilder text, int length);
    [DllImport("user32")] private static extern nint GetDlgItem(nint window, int id);
    [DllImport("user32")] private static extern nint SendMessage(nint window, uint message, nint w, nint l);
}
