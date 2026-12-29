using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>Saving AWC files with encrypted audio. The key comes from the game, so these need it.</summary>
public class AwcSaveTests
{
    private static AwcFile Load(byte[] data)
    {
        var awc = new AwcFile();
        awc.Load((byte[])data.Clone(), new RpfBinaryFileEntry { Name = "test.awc" });
        Assert.Null(awc.ErrorMessage);
        return awc;
    }

    private static AwcFile Create(bool contiguous, bool encrypted, byte[] pcm)
    {
        var awc = new AwcFile { Magic = 0x54414441, ContiguousPackingFlag = contiguous, DataEncryptedFlag = encrypted };
        AwcChunk[] chunks =
        [
            new AwcFormatChunk(new AwcChunkInfo { Type = AwcChunkType.format }) { Samples = (uint)pcm.Length / 2, SamplesPerSecond = 32000 },
            new AwcDataChunk(new AwcChunkInfo { Type = AwcChunkType.data }) { Data = pcm },
        ];
        var stream = new AwcStream(new AwcStreamInfo { Id = 1 }, awc) { Chunks = chunks };
        stream.ExpandChunks();
        awc.Streams = [stream];
        awc.BuildStreamInfos();
        return awc;
    }

    [Theory, Trait("Category", "GameData")]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)] // only the packing: this used to be encrypted
    [InlineData(false, false, false)]
    public void Only_the_encrypted_flag_encrypts_the_audio(bool contiguous, bool encryptedFlag, bool encrypted)
    {
        GameData.Require();
        var pcm = Enumerable.Range(1, 101 * 2).Select(i => (byte)i).ToArray(); // an odd number of samples, so not whole cipher blocks

        var saved = Create(contiguous, encryptedFlag, pcm).Save();

        Assert.Equal(encrypted, saved.AsSpan().IndexOf(pcm.AsSpan(0, 32)) < 0);
        var loaded = Load(saved);
        Assert.Equal(pcm, loaded.Streams![0].GetPcmData());
        Assert.Equal(saved, loaded.Save());
    }

    [Fact, Trait("Category", "GameData")]
    public void Saving_a_game_file_gives_the_same_bytes()
    {
        var files = GameData.Require().Sample(new GameFormat("awc", typeof(AwcFile), n => n.EndsWith(".awc")), 200, 20);
        Assert.All(files, entry =>
        {
            var data = entry.File.ExtractFile(entry);
            Assert.True(data.AsSpan().SequenceEqual(Load(data).Save()), entry.Path);
        });
    }
}
