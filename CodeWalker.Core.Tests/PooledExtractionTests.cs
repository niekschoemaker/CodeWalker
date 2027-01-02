using System.Buffers;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// The pooled extraction GameFileCache streams resources with has to give the same bytes as ExtractFile.
/// </summary>
public class PooledExtractionTests
{
    public static TheoryData<string> Formats => new() { "ydr", "ydd", "ytd", "yft", "ybn", "ycd", "yld", "yed" };

    [Theory]
    [MemberData(nameof(Formats))]
    public void Pooled_resource_matches_ExtractFile(string ext)
    {
        var data = GameData.Require();
        var settings = TestSettings.Current;
        var format = new GameFormat(ext, typeof(object), n => n.EndsWith($".{ext}"));
        int compared = 0, encrypted = 0;
        foreach (var entry in data.Sample(format, settings.SampleSize, settings.MaxFileMB).OfType<RpfResourceFileEntry>())
        {
            var size = entry.SystemSize + entry.GraphicsSize;
            var rpf = entry.File!;
            var pooled = rpf.ExtractFileResourcePooled(entry);
            var expected = rpf.ExtractFile(entry);
            if (pooled is null)
            {
                // Only when the data doesn't decompress to the resource's size, which ExtractFile has to deal with.
                Assert.True(expected?.Length != size, $"{entry.Path}: pooled extraction failed but ExtractFile gave {size} bytes");
                continue;
            }
            try
            {
                Assert.NotNull(expected);
                Assert.True(expected.AsSpan().SequenceEqual(pooled.AsSpan(0, size)), $"{entry.Path} ({(entry.IsEncrypted ? "encrypted" : "not encrypted")}) differs");
                compared++;
                if (entry.IsEncrypted) encrypted++;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(pooled);
            }
        }
        Assert.True(compared > 0, $"no {ext} files were compared");
        TestContext.Current.SendDiagnosticMessage($"{ext}: {compared} compared, {encrypted} of them encrypted");
    }

    // Malformed, but des_bridge_root.ydr and 17 other files in the game's archives are like this.
    [Fact]
    public void Resource_with_8_extra_bytes_before_its_data_is_extracted()
    {
        WithResource(file => [.. file[..16], 1, 2, 3, 4, 5, 6, 7, 8, .. file[16..]], (rpf, entry, expected) =>
        {
            Assert.Equal(expected, rpf.ExtractFile(entry));
            var pooled = rpf.ExtractFileResourcePooled(entry);
            Assert.NotNull(pooled);
            Assert.Equal(expected, pooled[..expected.Length]);
            ArrayPool<byte>.Shared.Return(pooled);
            Assert.NotNull(RpfFile.GetFile<YtdFile>(entry).TextureDict);
        });
    }

    [Fact]
    public void Damaged_resource_is_reported_and_keeps_its_size()
    {
        WithResource(file => [.. file[..16], .. Enumerable.Repeat((byte)0xFF, 64)], (rpf, entry, _) =>
        {
            var size = entry.FileSize;
            Assert.Null(rpf.ExtractFileResourcePooled(entry));
            Assert.Throws<InvalidDataException>(() => RpfFile.GetFile<YtdFile>(entry));
            Assert.Equal(size, entry.FileSize); // every attempt used to take 16 off it
        });
    }

    private static void WithResource(Func<byte[], byte[]> change, Action<RpfFile, RpfResourceFileEntry, byte[]> test)
    {
        var dir = Directory.CreateTempSubdirectory("codewalker-tests").FullName;
        try
        {
            var file = XmlYtd.GetYtd("<TextureDictionary />").Save();
            var rpf = RpfFile.CreateNew(dir, "test.rpf");
            var entry = Assert.IsType<RpfResourceFileEntry>(RpfFile.CreateFile(rpf.Root!, "test.ytd", change(file)));
            test(rpf, entry, ResourceBuilder.Decompress(file.AsSpan(16)));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    // Streamed resources in the base game aren't encrypted, so the in-place decryption is checked on its own,
    // against the copying versions, with buffers bigger than the data as a pooled one would be.
    [Theory]
    [InlineData(1000)]
    [InlineData(1_000_000)] // big enough for NG decryption to run in parallel
    public void In_place_decryption_matches_DecryptAES_and_DecryptNG(int length)
    {
        GameData.Require(); // loads the keys
        var data = new byte[length];
        new Random(length).NextBytes(data);
        var buffer = new byte[length + 4096];
        new Random(1).NextBytes(buffer);
        var tail = buffer[length..];

        data.CopyTo(buffer, 0);
        GTACrypto.DecryptAESInPlace(buffer.AsSpan(0, length));
        Assert.Equal(GTACrypto.DecryptAES(data), buffer[..length]);
        Assert.Equal(tail, buffer[length..]);

        var key = GTACrypto.GetNGKey("test.ydr", (uint)length);
        data.CopyTo(buffer, 0);
        GTACrypto.DecryptNG(buffer, length, key);
        Assert.Equal(GTACrypto.DecryptNG((byte[])data.Clone(), key), buffer[..length]);
        Assert.Equal(tail, buffer[length..]);
    }
}
