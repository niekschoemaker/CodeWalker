using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public sealed class RpfWriteTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("RpfWriteTests").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    private RpfFile Reload(string name)
    {
        var rpf = new RpfFile(Path.Combine(folder, name), name);
        rpf.ScanStructure();
        return rpf;
    }

    [Fact]
    public void File_names_can_take_more_than_64_KB()
    {
        var rpf = RpfFile.CreateNew(folder, "names.rpf");
        var names = Enumerable.Range(0, 400).Select(i => $"{i:0000}_{new string('x', 200)}.txt").ToArray(); // about 80 KB
        foreach (var name in names) RpfFile.CreateFile(rpf.Root, name, [1, 2, 3]);

        var files = Reload("names.rpf").Root.Files;
        Assert.Equal(names, files.Select(f => f.Name).Order());
        Assert.Equal([1, 2, 3], files[^1].File.ExtractFile(files[^1]));
    }

    [Fact]
    public void New_files_do_not_overwrite_others_after_an_empty_file()
    {
        var rpf = RpfFile.CreateNew(folder, "holes.rpf");
        var random = new Random(1);
        byte[] Data(int length) { var d = new byte[length]; random.NextBytes(d); return d; }
        var big = Data(20000);
        var bigEntry = RpfFile.CreateFile(rpf.Root, "big.bin", big);
        var empty = RpfFile.CreateFile(rpf.Root, "empty.bin", []);
        var last = Data(3000);
        RpfFile.CreateFile(rpf.Root, "last.bin", last);
        empty.FileOffset = bigEntry.FileOffset + 2; // other tools put empty files anywhere

        var added = Data(1000);
        RpfFile.CreateFile(rpf.Root, "added.bin", added);

        var files = Reload("holes.rpf").Root.Files.ToDictionary(f => f.Name, f => f.File.ExtractFile(f));
        Assert.Equal(big, files["big.bin"]);
        Assert.Equal(last, files["last.bin"]);
        Assert.Equal(added, files["added.bin"]);
    }
}
