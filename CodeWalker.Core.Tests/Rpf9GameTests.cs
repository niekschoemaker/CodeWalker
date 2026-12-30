using System.Numerics;
using System.Text.RegularExpressions;
using System.Xml;
using CodeWalker.GameFiles;
using CodeWalker.Utils;

namespace CodeWalker.Core.Tests;

/// <summary>Scans the archives in <see cref="TestSettings.Rpf9Path"/> once. The keys come from the files in that folder.</summary>
public sealed class Rpf9GameFiles
{
    public string? Folder { get; } = TestSettings.Current.Rpf9Path;
    public List<Rpf9FileEntry> Files { get; } = [];

    public Rpf9GameFiles()
    {
        if (!Directory.Exists(Folder)) return;
        string[] sources = [Rpf9Keys.KeyFileName, "game_scarlett_master.exe", "eboot.bin"];
        var keys = sources.Select(name => Path.Combine(Folder, name)).FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("No exe or key file in Rpf9Path.");
        if (Path.GetExtension(keys) == ".dat") Rpf9Keys.LoadKeyFile(keys, null);
        else Rpf9Keys.Load(keys, null);

        var paths = Directory.GetFiles(Folder, "*.rpf", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase);
        var archives = paths.AsParallel().AsOrdered().Select(path =>
        {
            var rpf = new RpfFile(path, Path.GetRelativePath(Folder, path));
            rpf.ScanStructure();
            return rpf;
        }).ToList();
        foreach (var rpf in archives) Add(rpf);
    }

    private void Add(RpfFile rpf)
    {
        Files.AddRange(rpf.AllEntries!.OfType<Rpf9FileEntry>());
        foreach (var child in rpf.Children ?? []) Add(child);
    }
}

/// <summary>Reads real RPF9 files with every reader. These only check that the result makes sense, as there's nothing to compare it with.</summary>
[Trait("Category", "GameData")]
public class Rpf9GameTests(Rpf9GameFiles game) : IClassFixture<Rpf9GameFiles>
{
    private const int MaxFileSize = 60_000_000;

    private List<Rpf9FileEntry> Sample(Func<Rpf9FileEntry, bool> filter, int size)
    {
        if (!Directory.Exists(game.Folder)) Assert.Skip("Set CODEWALKER_RPF9_PATH (or Rpf9Path in testsettings.local.json) to run the RPF9 file tests.");
        var matching = game.Files.Where(filter).ToList();
        Assert.NotEmpty(matching);
        var sample = size <= 0 || matching.Count <= size ? matching : Enumerable.Range(0, size).Select(i => matching[(int)((long)i * matching.Count / size)]).ToList();
        return sample.Where(e => e.UncompressedSize <= MaxFileSize).ToList();
    }

    private static void CheckAll(IEnumerable<Rpf9FileEntry> files, Action<Rpf9FileEntry, byte[]> check)
    {
        var errors = files.AsParallel().AsOrdered().Select(entry =>
        {
            try
            {
                var data = Rpf9Archive.ExtractFile(entry);
                Assert.Equal(entry.UncompressedSize, data.Length);
                check(entry, data);
                return null;
            }
            catch (Exception ex)
            {
                return $"{entry.Path}: {ex.Message}";
            }
        }).OfType<string>().ToList();
        Assert.True(errors.Count == 0, $"{errors.Count} files failed:\n" + string.Join("\n", errors.Take(10)));
    }

    private void CheckFiles(string extension, Action<Rpf9FileEntry, byte[]> check) =>
        CheckAll(Sample(e => e.NameLower.EndsWith(extension), TestSettings.Current.SampleSize), check);

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && v.Length() < 1e6f;

    [Fact]
    public void Encrypted_files_are_extracted() => CheckAll(Sample(e => e.IsEncrypted, TestSettings.Current.SampleSize * 20), (_, _) => { });

    [Theory]
    [InlineData(".zdr")]
    [InlineData(".zdd")]
    [InlineData(".zft")]
    public void Models(string extension) => CheckFiles(extension, (entry, data) =>
    {
        var items = Rpf9Drawable.Read(data, entry.VirtualSize);
        Assert.NotEmpty(items);
        var geometries = items.SelectMany(item => item.Drawable.AllModels ?? []).SelectMany(model => model.Geometries ?? []).ToList();
        Assert.NotEmpty(geometries);
        foreach (var geometry in geometries)
        {
            var vertices = geometry.VertexData;
            Assert.True(geometry.IndexBuffer.Indices.Max() < vertices.VertexCount, "an index is too high");
            for (int i = 0; i < Math.Min(vertices.VertexCount, 500); i++)
            {
                var at = i * vertices.VertexStride;
                Assert.True(IsFinite(new(BitConverter.ToSingle(vertices.VertexBytes, at), BitConverter.ToSingle(vertices.VertexBytes, at + 4), BitConverter.ToSingle(vertices.VertexBytes, at + 8))), "a position isn't valid");
            }
        }
    });

    [Fact]
    public void Texture_dictionaries() => CheckFiles(".ztd", (entry, data) =>
    {
        var notes = new List<string>();
        var textures = Rpf9Texture.ReadDictionary(data, entry.VirtualSize, notes).Textures?.DataItems ?? [];
        //some formats can't be shown, such as BC6H. That has to be the reason when there's nothing.
        Assert.All(notes, note => Assert.EndsWith("not supported", note));
        Assert.All(textures, texture => Assert.Equal(texture!.Width * texture.Height * 4, DDSIO.GetPixels(texture, 0).Length));
    });

    [Fact]
    public void Texture_packs()
    {
        Sample(_ => true, 1); //skips when there are no files
        var packs = Directory.GetFiles(game.Folder!, "*.ttpf", SearchOption.AllDirectories);
        var read = 0;
        Parallel.ForEach(packs, path =>
        {
            using var pack = new Rpf9Ttdb(path);
            var keys = pack.Index.Keys.Order().ToList();
            for (int i = 0; i < Math.Min(keys.Count, 5); i++)
            {
                Texture texture;
                try
                {
                    texture = pack.GetTexture(keys[i * keys.Count / 5 % keys.Count]);
                }
                catch (NotSupportedException)
                {
                    continue; //the format, or it needs BCPack.dll
                }
                Assert.Equal(texture.Width * texture.Height * 4, DDSIO.GetPixels(texture, 0).Length);
                Interlocked.Increment(ref read);
            }
        });
        Assert.True(read > 0);
    }

    [Fact]
    public void Collisions() => CheckFiles(".zbn", (entry, data) =>
    {
        var bounds = Rpf9Bounds.Read(data, (int)entry.VirtualSize, ".zbn", out _);
        Assert.True(IsFinite(bounds.BoxMin) && IsFinite(bounds.BoxMax));
    });

    [Fact]
    public void Nav_meshes() => CheckFiles(".znv", (entry, data) =>
    {
        var ynv = Rpf9Navmesh.Read(data, entry.Name, entry, out var info);
        Assert.Equal(info.Polygons, ynv.Polys!.Count);
        Assert.All(ynv.Polys, p => Assert.All(p.Vertices, v => Assert.True(IsFinite(v))));
    });

    [Fact]
    public void Clips() => CheckFiles(".zcd", CheckClips);

    [Fact]
    public void Clips_with_a_short_name() =>
        CheckAll(Sample(e => Regex.IsMatch(e.NameLower, @"^\w{1,10}_clip\.zcd$"), TestSettings.Current.SampleSize), CheckClips);

    private static void CheckClips(Rpf9FileEntry entry, byte[] data)
    {
        var dictionary = Rpf9Anim.Read(data, entry.VirtualSize);
        if (entry.IsNamed) Assert.Equal(Path.GetFileNameWithoutExtension(entry.Name), dictionary.Name, ignoreCase: true);
        Assert.NotEmpty(Rpf9Anim.Summary(dictionary));
    }

    [Fact]
    public void Audio() => CheckFiles(".awc", (_, data) =>
    {
        foreach (var sound in Rpf9Awc.Sounds(data).Where(s => s.Playable).Take(2))
        {
            var bytes = Rpf9Awc.DecodePcm(data, sound).Take(20).Sum(piece => (long)piece.Length);
            Assert.True(bytes > 0 || sound.Frames == 0, "there's no audio");
        }
    });

    [Theory]
    [InlineData(".zmt")]
    [InlineData(".zmap")]
    [InlineData(".ztyp")]
    [InlineData(".zas")]
    [InlineData(".zascd")]
    [InlineData(".zcov")]
    [InlineData(".zldbmt")]
    [InlineData(".zfc")]
    [InlineData(".zlfc")]
    public void Metadata(string extension) => CheckFiles(extension, (entry, data) =>
    {
        var doc = new XmlDocument();
        doc.LoadXml(Rpf9Psin.ToXml(data, entry));
        Assert.True(doc.DocumentElement!.HasChildNodes || doc.DocumentElement.HasAttributes);
    });

    [Fact]
    public void Kits() => CheckFiles(".zkit", (entry, data) => Assert.NotEmpty(Rpf9Kit.Read(data, entry).PartList));

    [Fact]
    public void Secondary_motion() => CheckFiles(".zsm", (_, data) => Assert.NotEmpty(Rpf9SecMotion.Summary(Rpf9SecMotion.Read(data))));

    [Fact]
    public void Secondary_motion_maps() => CheckFiles(".zsmam", (_, data) => Assert.NotEmpty(Rpf9SecMotion.ReadAssetMap(data)));

    [Fact]
    public void Animation_dictionaries() => CheckFiles(".zad", (entry, data) => Assert.NotEmpty(Rpf9Anim.AnimDictionarySummary(data, entry.VirtualSize)));

    [Fact]
    public void Scripts() => CheckFiles(".zscript", (entry, data) => Assert.NotEmpty(Rpf9Script.Summary(data, entry.Name, [])));

    [Fact]
    public void Audio_settings() => CheckFiles(".rel", (entry, data) => Assert.NotEmpty(Rpf9Rel.Summary(data, entry.NameLower)));
}
