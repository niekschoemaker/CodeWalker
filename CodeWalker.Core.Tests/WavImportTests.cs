using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class WavImportTests
{
    private static readonly byte[] Samples = [1, 0, 2, 0, 3, 0, 4, 0];

    private static byte[] Wav(short format = 1, short channels = 1, int rate = 32000, short bits = 16, bool extensible = false, bool list = false, uint? dataLength = null)
    {
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms, Encoding.ASCII);
        void Chunk(string id, uint length) { w.Write(Encoding.ASCII.GetBytes(id)); w.Write(length); }
        Chunk("RIFF", 0);
        w.Write("WAVE"u8);
        if (list)
        {
            Chunk("LIST", 3); // an odd length, so there's a padding byte
            w.Write(new byte[4]);
        }
        Chunk("fmt ", extensible ? 40u : 16u);
        w.Write(extensible ? (short)-2 : format);
        w.Write(channels); w.Write(rate); w.Write(rate * channels * bits / 8); w.Write((short)(channels * bits / 8)); w.Write(bits);
        if (extensible)
        {
            w.Write((short)22); w.Write(bits); w.Write(0); w.Write(format); w.Write(new byte[14]);
        }
        Chunk("data", dataLength ?? (uint)Samples.Length);
        w.Write(Samples);
        return ms.ToArray();
    }

    private static AwcStream Import(byte[] wav)
    {
        var stream = new AwcStream(new AwcFile()) { FormatChunk = new AwcFormatChunk(new AwcChunkInfo { Type = AwcChunkType.format }) };
        stream.ParseWavFile(wav);
        return stream;
    }

    public static TheoryData<byte[]> Supported => [Wav(), Wav(list: true), Wav(extensible: true), Wav(dataLength: uint.MaxValue)];

    [Theory, MemberData(nameof(Supported))]
    public void Reads_the_samples(byte[] wav)
    {
        var stream = Import(wav);
        Assert.Equal(Samples, stream.DataChunk!.Data);
        Assert.Equal(32000, stream.FormatChunk!.SamplesPerSecond);
    }

    public static TheoryData<byte[]> Unsupported => [Wav(format: 3, bits: 32), Wav(channels: 2), Wav(bits: 8), Wav(rate: 96000), Wav()[..20]];

    [Theory, MemberData(nameof(Unsupported))]
    public void Refuses_what_would_turn_into_noise(byte[] wav) => Assert.Throws<InvalidDataException>(() => Import(wav));
}
