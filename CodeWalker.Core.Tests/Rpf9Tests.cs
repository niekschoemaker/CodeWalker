using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>Reads RPF9 archives that are made here, with made up keys.</summary>
public sealed class Rpf9Tests : IDisposable
{
    private const uint HeaderKeyId = 0x10000001, TocKeyId = 0x10000002, DataKeyId = 0x10000021;
    private static readonly byte[] HeaderKey = Bytes(32, 1), TocKey = Bytes(32, 2), DataKey = Bytes(32, 3), HeaderIv = Bytes(16, 4);

    private readonly string folder = Directory.CreateTempSubdirectory("Rpf9Tests").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    private sealed record Item(string Name, byte ExtensionId, byte[] Data, bool Compress = false, bool Encrypt = false, bool Named = true);

    private static byte[] Bytes(int count, int seed)
    {
        var bytes = new byte[count];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    private static byte[] Text(int count) => Encoding.ASCII.GetBytes(string.Concat(Enumerable.Range(0, count).Select(i => $"line {i}\n")));

    /// <summary>Makes a key file, and a list with the names of the items.</summary>
    private void LoadKeys(params Item[] named)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("G6KY"u8);
        w.Write(1);
        w.Write(new byte[32]);
        w.Write(4);
        void Key(uint id, byte cipher, bool encrypts, byte[] key)
        {
            w.Write((ushort)1);
            w.Write((ushort)36);
            w.Write(id);
            w.Write([0, cipher, (byte)(encrypts ? 1 : 0), 0]);
            w.Write(key);
        }
        Key(HeaderKeyId, 16, false, HeaderKey);
        Key(TocKeyId, 16, false, TocKey);
        Key(DataKeyId, 17, true, DataKey);
        w.Write((ushort)2);
        w.Write((ushort)16);
        w.Write(16);
        w.Write(HeaderIv);

        var keyFile = Path.Combine(folder, "keys.dat");
        File.WriteAllBytes(keyFile, ms.ToArray());
        var namesFile = Path.Combine(folder, "names.txt");
        File.WriteAllLines(namesFile, named.Select(item => $"{Rpf9Strings.NameHash(item.Name):x16}\t{item.Name}"));
        Rpf9Keys.LoadKeyFile(keyFile, namesFile);
    }

    private static byte[] Build(bool encryptToc, params Item[] items)
    {
        const int columnCount = 3; //file, encryption and name
        const int blocks = 48; //key descriptor (32), and the iv of the table of contents
        const int start = 0x40 + blocks;
        var indices = start + 24 * columnCount;
        var records = (indices + 4 * items.Length * columnCount + 7) & ~7;
        var fileRecords = 0;
        var encryptionRecords = 24 * items.Length;
        var nameRecords = encryptionRecords + 64 * items.Length;
        var end = (records + nameRecords + 8 * items.Length + 15) & ~15;

        var toc = new byte[end];
        void U32(int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(toc.AsSpan(at), v);
        void U64(int at, ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(toc.AsSpan(at), v);
        U32(0, 0x52504639);
        U32(4, (uint)end);
        U32(8, (uint)end);
        U32(0x1C, blocks);
        toc[0x20] = columnCount;
        U32(0x24, (uint)items.Length);
        toc[0x2C] = 4;
        toc[0x2E] = (byte)(encryptToc ? 1 : 0);
        U32(0x30, 16);

        U32(0x40, TocKeyId);
        Bytes(16, 5).CopyTo(toc, 0x46);
        var tocIv = Bytes(16, 6);
        tocIv.CopyTo(toc, start - 16);

        void Column(int i, ulong hash, int offset, int size)
        {
            U64(start + 24 * i, hash);
            U32(start + 24 * i + 12, (uint)offset);
            U32(start + 24 * i + 16, (uint)size);
        }
        Column(0, 0x33f70dfaf2c50989, fileRecords, 24);
        Column(1, 0x286030a358a789fb, encryptionRecords, 64);
        Column(2, 0x73bcb72dce74f11f, nameRecords, 8);

        using var data = new MemoryStream();
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var stored = item.Data.ToArray();
            if (item.Compress)
            {
                using var ms = new MemoryStream();
                using (var zlib = new ZLibStream(ms, CompressionLevel.Optimal)) zlib.Write(item.Data);
                stored = ms.ToArray();
            }
            Array.Resize(ref stored, (stored.Length + 15) & ~15);
            var record = records + encryptionRecords + 64 * i;
            if (item.Encrypt)
            {
                //the first 64 bytes, then 32 of every 96, and the last 48
                var iv = Bytes(16, 100 + i);
                U32(record, DataKeyId);
                toc[record + 4] = 17;
                iv.CopyTo(toc, record + 6);
                U64(record + 24, 64);
                U64(record + 32, 32);
                U64(record + 40, 64);
                U64(record + 48, 48);
                var encrypted = new HashSet<int>(Enumerable.Range(0, 4));
                for (int b = 4; b < stored.Length / 16; b += 6) { encrypted.Add(b); encrypted.Add(b + 1); }
                for (int b = Math.Max(stored.Length / 16 - 3, 0); b < stored.Length / 16; b++) encrypted.Add(b);
                using var aes = Aes.Create();
                aes.Key = DataKey;
                foreach (var block in encrypted.Where(b => b < stored.Length / 16))
                {
                    var counter = BinaryPrimitives.ReadUInt128BigEndian(iv) + (uint)block;
                    var key = new byte[16];
                    BinaryPrimitives.WriteUInt128BigEndian(key, counter);
                    key = aes.EncryptEcb(key, PaddingMode.None);
                    for (int j = 0; j < 16; j++) stored[block * 16 + j] ^= key[j];
                }
            }

            var row = indices + 4 * columnCount * i;
            U32(row, (uint)i);
            U32(row + 4, item.Encrypt ? (uint)i : 0xFFFFFFFF);
            U32(row + 8, (uint)i);
            U32(records + 24 * i, (uint)((end + data.Length) / 16));
            toc[records + 24 * i + 5] = item.ExtensionId;
            U64(records + 24 * i + 8, (ulong)stored.Length / 16);
            U64(records + 24 * i + 16, (ulong)item.Data.Length);
            U64(records + nameRecords + 8 * i, Rpf9Strings.NameHash(item.Name));
            data.Write(stored);
        }

        if (encryptToc)
        {
            void Encrypt(int from, int to, byte[] key, byte[] iv)
            {
                using var aes = Aes.Create();
                aes.Key = key;
                aes.EncryptCbc(toc.AsSpan(from, to - from), iv, PaddingMode.None).CopyTo(toc, from);
            }
            //the columns don't start or end at a multiple of 16, but the part that is encrypted does
            Encrypt(0x40, start - 16, HeaderKey, HeaderIv);
            Encrypt(start, end, TocKey, tocIv);
        }
        return [.. toc, .. data.ToArray()];
    }

    private RpfFile Scan(byte[] archive)
    {
        var path = Path.Combine(folder, "test.rpf");
        File.WriteAllBytes(path, archive);
        var rpf = new RpfFile(path, "test.rpf");
        rpf.ScanStructure();
        Assert.Null(rpf.LastError);
        return rpf;
    }

    private static RpfFileEntry Find(RpfFile rpf, string path) =>
        Assert.Single(rpf.AllEntries!.OfType<RpfFileEntry>(), e => e.Path == path);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Files_are_listed_and_extracted(bool encryptToc)
    {
        Item[] items =
        [
            new("data/stored", 64, Bytes(5000, 10)),
            new("data/levels/compressed", 1, Text(30000), Compress: true),
            new("data/levels/both", 1, Text(20000), Compress: true, Encrypt: true),
            new("encrypted", 66, Bytes(4096, 11), Encrypt: true),
            new("qz_name_that_is_not_known", 255, Text(10), Named: false),
        ];
        LoadKeys(items.Where(item => item.Named).ToArray());

        var rpf = Scan(Build(encryptToc, items));

        Assert.True(rpf.IsRpf9);
        string[] paths = ["test.rpf\\data\\stored.mrf", "test.rpf\\data\\levels\\compressed.zmf", "test.rpf\\data\\levels\\both.zmf", "test.rpf\\encrypted.gfx",
            $"test.rpf\\_unnamed\\{Rpf9Strings.NameHash("qz_name_that_is_not_known"):x16}.bin"];
        Assert.Equal(paths.Order(), rpf.AllEntries!.OfType<RpfFileEntry>().Select(e => e.Path).Order());
        for (int i = 0; i < items.Length; i++)
        {
            var entry = Find(rpf, paths[i]);
            Assert.Equal(items[i].Data.Length, entry.GetFileSize());
            Assert.Equal(items[i].Data, rpf.ExtractFile(entry));
        }
        Assert.Equal(5u, rpf.TotalFileCount);
    }

    [Fact]
    public void Encrypted_parts_can_overlap_in_small_files()
    {
        var items = Enumerable.Range(1, 30).Select(i => new Item("small" + i, 64, Bytes(i * 16, i), Encrypt: true)).ToArray();
        LoadKeys(items);

        var rpf = Scan(Build(false, items));

        Assert.All(items, item => Assert.Equal(item.Data, rpf.ExtractFile(Find(rpf, $"test.rpf\\{item.Name}.mrf"))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_archives_are_scanned(bool compress)
    {
        Item inner = new("inside", 64, Text(5000), Compress: true), outer = new("packs/nested", 0, Build(true, inner), compress);
        LoadKeys(inner, outer);

        var rpf = Scan(Build(false, outer));

        var child = Assert.Single(rpf.Children!);
        Assert.Same(rpf, child.Parent);
        var entry = Find(child, "test.rpf\\packs\\nested.rpf\\inside.mrf");
        Assert.Equal(inner.Data, child.ExtractFile(entry));
        Assert.Equal(2u, rpf.GrandTotalRpfCount);
    }

    [Fact]
    public void Archives_cannot_be_changed()
    {
        Item item = new("file", 64, Text(100));
        LoadKeys(item);
        var archive = Build(false, item);
        var rpf = Scan(archive);
        var entry = Find(rpf, "test.rpf\\file.mrf");

        Assert.Throws<NotSupportedException>(() => RpfFile.CreateFile(rpf.Root, "new.txt", [1]));
        Assert.Throws<NotSupportedException>(() => RpfFile.CreateFile(rpf.Root, "file.mrf", [1]));
        Assert.Throws<NotSupportedException>(() => RpfFile.CreateDirectory(rpf.Root, "new"));
        Assert.Throws<NotSupportedException>(() => RpfFile.CreateNew(rpf.Root, "new.rpf"));
        Assert.Throws<NotSupportedException>(() => RpfFile.RenameEntry(entry, "other.mrf"));
        Assert.Throws<NotSupportedException>(() => RpfFile.DeleteEntry(entry));
        Assert.Throws<NotSupportedException>(() => RpfFile.SetEncryptionType(rpf, RpfEncryption.OPEN));
        Assert.Throws<NotSupportedException>(() => RpfFile.Defragment(rpf));

        Assert.Equal("file.mrf", entry.Name);
        Assert.Equal(archive, File.ReadAllBytes(Path.Combine(folder, "test.rpf")));
    }

    [Fact]
    public void Damaged_files_give_an_error()
    {
        Item item = new("file", 64, Text(5000), Compress: true);
        LoadKeys(item);
        var archive = Build(false, item);
        var rpf = Scan(archive[..^64]);

        Assert.Null(rpf.ExtractFile(Find(rpf, "test.rpf\\file.mrf")));
        Assert.NotNull(rpf.LastError);
    }

    [Fact]
    public void Names_are_hashed_like_paths()
    {
        Assert.Equal(0xcbd8a7b341bd9b02ul, Rpf9Strings.NameHash("hello")); //MurmurHash3 x64-128
        Assert.Equal(Rpf9Strings.NameHash("data/levels/some_long_name.txt"), Rpf9Strings.NameHash("Data\\Levels\\SOME_long_name.txt"));
    }

    [Fact]
    public void Names_can_come_from_a_compressed_list()
    {
        var path = Path.Combine(folder, "names.txt.gz");
        using (var writer = new StreamWriter(new GZipStream(File.Create(path), CompressionLevel.Optimal)))
        {
            writer.Write("//comment\nqz_Test_Name\n\nqz_folder/qz_file.gfx\n");
        }

        Rpf9Strings.Load(path);

        Assert.Equal("qz_Test_Name", Rpf9Strings.Get(JenkHash.GenHash("qz_Test_Name")));
        Assert.Equal("qz_Test_Name", Rpf9Strings.Get(JenkHash.GenHash("qz_test_name")));
        Assert.Equal("qz_folder/qz_file.gfx", Rpf9Strings.Names64[Rpf9Strings.NameHash("qz_folder/qz_file")]);
        Assert.False(Rpf9Strings.Names64.ContainsKey(Rpf9Strings.NameHash("//comment")));
    }
}
