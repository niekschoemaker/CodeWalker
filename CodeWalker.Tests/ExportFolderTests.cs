using System.Reflection;

namespace CodeWalker.Tests;

public class ExportFolderTests
{
    [Fact]
    public void Files_with_the_same_name_get_their_own_folder()
    {
        var method = typeof(ExploreForm).GetMethod("GetExportFolder", BindingFlags.NonPublic | BindingFlags.Static)!;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string Folder(string name) => (string)method.Invoke(null, [@"C:\out\", name, names])!;

        Assert.Equal(@"C:\out\", Folder("a.ytd"));
        Assert.Equal(@"C:\out\", Folder("b.ytd"));
        Assert.Equal(@"C:\out\a.ytd (2)\", Folder("a.ytd"));
        Assert.Equal(@"C:\out\A.YTD (3)\", Folder("A.YTD"));
        Assert.Equal(@"C:\out\", Folder("a.ydr"));
    }
}
