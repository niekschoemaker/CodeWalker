using System.Buffers.Binary;
using System.Xml;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>Importing AWC files with several channels, which are stored together in blocks.</summary>
public sealed class AwcChannelTests : IDisposable
{
    private const int Rate = 32000;
    private readonly string folder = Directory.CreateTempSubdirectory("AwcChannelTests").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    private static byte[] Sine(int samples, int period)
    {
        var pcm = new byte[samples * 2];
        for (int i = 0; i < samples; i++) BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2), (short)(12000 * Math.Sin(i * Math.Tau / period)));
        return pcm;
    }

    private string AddChannel(string name, byte[] pcm)
    {
        using var w = new BinaryWriter(File.Create(Path.Combine(folder, $"{name}.wav")));
        w.Write("RIFF"u8); w.Write(36 + pcm.Length); w.Write("WAVEfmt "u8); w.Write(16);
        w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(pcm.Length); w.Write(pcm);
        return $"""
            <Item><Name>{name}</Name><FileName>{name}.wav</FileName>
              <StreamFormat><Codec>ADPCM</Codec><Samples value="{pcm.Length / 2}" /><SampleRate value="{Rate}" /><Headroom value="0" /></StreamFormat>
            </Item>
            """;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(101)]
    [InlineData(4088)]
    [InlineData(4089)]
    [InlineData(50000)]
    [InlineData(200000)]
    public void The_end_of_a_sound_is_not_cut_off(int samples)
    {
        var pcm = Sine(samples, 90);
        BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(^2), 9000);

        var encoded = ADPCMCodec.EncodeADPCM(pcm, samples);
        var decoded = ADPCMCodec.DecodeADPCM(encoded, samples);

        Assert.Equal((samples + 1) / 2 + (samples + 4087) / 4088 * 4, encoded.Length);
        Assert.True(decoded.Length >= pcm.Length);
        var last = Math.Max(samples - 40, 1); //the encoder needs some samples to get up to speed
        for (int i = last; i < samples - 1; i++)
        {
            Assert.InRange(BinaryPrimitives.ReadInt16LittleEndian(decoded.AsSpan(i * 2)) - BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 2)), -1500, 1500);
        }
    }

    [Theory] //in samples, a block has room for about 60000 of every channel
    [InlineData(50000, 50000, 50000)]
    [InlineData(200000, 20000, 200000)]
    [InlineData(20000, 200000, 70000)]
    [InlineData(200000, 130000, 1000)]
    public void Channels_can_have_different_lengths(params int[] lengths)
    {
        var pcm = lengths.Select((length, i) => Sine(length, 60 + 25 * i)).ToArray();
        var channels = string.Concat(pcm.Select((data, i) => AddChannel($"channel{i}", data)));
        var doc = new XmlDocument();
        doc.LoadXml($"""
            <AudioWaveContainer>
              <Version value="1" /><MultiChannel value="True" />
              <Streams>
                <Item><Name /><Chunks>
                  <Item><Type>streamformat</Type><BlockSize value="98304" /></Item>
                  <Item><Type>data</Type></Item>
                  <Item><Type>seektable</Type></Item>
                </Chunks></Item>
                {channels}
              </Streams>
            </AudioWaveContainer>
            """);

        var saved = XmlAwc.GetAwc(doc, folder).Save();
        var loaded = new AwcFile();
        loaded.Load((byte[])saved.Clone(), new RpfBinaryFileEntry { Name = "test.awc" });

        Assert.Null(loaded.ErrorMessage);
        for (int i = 0; i < pcm.Length; i++)
        {
            var stream = Assert.Single(loaded.Streams!, s => s.StreamFormat != null && s.Hash == new AwcStreamInfo { Id = JenkHash.GenHash(
                $"channel{i}") & 0x1FFFFFFF }.Id);
            Assert.Equal((uint)lengths[i], stream.StreamFormat!.Samples);
            var expected = ADPCMCodec.DecodeADPCM(ADPCMCodec.EncodeADPCM(pcm[i], lengths[i]), lengths[i])[..pcm[i].Length]; //it's stored with some loss
            var actual = stream.GetPcmData();
            Assert.True(actual.Length >= expected.Length, $"channel {i} has {actual.Length} bytes instead of {expected.Length}");
            Assert.True(actual.AsSpan(0, expected.Length).SequenceEqual(expected), $"channel {i} has other audio");
        }
        Assert.Equal(saved, loaded.Save());
    }
}
