using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Models with null pointers in their lists, as broken tools write them. The game's own files never have those for
/// models, geometries and shaders.
/// </summary>
public class MissingEntriesTests
{
    private const ulong SystemBase = 0x50000000;

    // High has models with 3, 1 and 2 geometries, and low has one with 1. Every geometry has its own shader, bounds and
    // vertex count, so a mix-up between them shows.
    private static string Model(params int[] shaders)
    {
        var sb = new StringBuilder("<Item><RenderMask value=\"255\" /><Geometries>");
        foreach (var s in shaders)
        {
            sb.Append($"""
                <Item><ShaderIndex value="{s}" />
                <BoundingBoxMin x="{-s - 1}" y="0" z="0" w="0" /><BoundingBoxMax x="{s + 1}" y="1" z="1" w="0" />
                <VertexBuffer><Flags value="0" /><Layout type="GTAV1"><Position /></Layout><Data>
                {string.Concat(Enumerable.Range(0, s + 3).Select(v => $"{v} {s} 0\n"))}</Data></VertexBuffer>
                <IndexBuffer><Data>0 1 2</Data></IndexBuffer></Item>
                """);
        }
        return sb.Append("</Geometries></Item>").ToString();
    }

    private static readonly string Xml = $"""
        <Drawable>
        <ShaderGroup><Shaders>{string.Concat(Enumerable.Range(0, 7).Select(i => $"<Item><Name>shader{i}</Name><FileName>shader{i}.sps</FileName></Item>"))}</Shaders></ShaderGroup>
        <DrawableModelsHigh>{Model(0, 1, 2)}{Model(3)}{Model(4, 5)}</DrawableModelsHigh>
        <DrawableModelsLow>{Model(6)}</DrawableModelsLow>
        </Drawable>
        """;

    private static byte[] Save() => XmlYdr.GetYdr(Xml).Save();

    /// <summary>Loads the test model after <paramref name="patch"/> changed its uncompressed data.</summary>
    private static YdrFile Load(Action<byte[], Drawable>? patch = null, uint version = 165)
    {
        var data = Save();
        var entry = RpfFile.CreateResourceFileEntry(ref data, 0);
        entry.Name = "test.ydr";
        data = ResourceBuilder.Decompress(data);
        patch?.Invoke(data, RpfFile.GetFile<YdrFile>(entry, (byte[])data.Clone()).Drawable);
        entry.GraphicsFlags = (entry.GraphicsFlags & 0x0FFFFFFF) | ((version & 0xF) << 28); // the version is in the top bits of both flags
        Assert.Equal((int)version, entry.Version);
        return RpfFile.GetFile<YdrFile>(entry, data);
    }

    private static YdrFile Reload(YdrFile ydr)
    {
        var result = new YdrFile();
        result.Load(ydr.Save());
        return result;
    }

    private static void Clear(byte[] data, ulong listPointer, int index) => Array.Clear(data, (int)(listPointer - SystemBase) + index * 8, 8);

    /// <summary>The shader of every geometry, by model, after checking that its other data is its own too.</summary>
    private static string Describe(DrawableModel[]? models)
    {
        return string.Join(" | ", (models ?? []).Select(m =>
        {
            var geometries = m.Geometries ?? [];
            Assert.Equal(geometries.Length, m.GeometriesCount1);
            Assert.Equal(geometries.Length, m.ShaderMapping?.Length ?? 0);
            Assert.Equal(geometries.Length > 1 ? geometries.Length + 1 : geometries.Length, m.BoundsData?.Length ?? 0);
            foreach (var g in geometries)
            {
                Assert.Equal(g.ShaderID + 3, (int)g.VertexBuffer!.VertexCount);
                Assert.Equal(g.ShaderID + 1, g.AABB.Max.X);
            }
            return string.Join(",", geometries.Select(g => g.ShaderID));
        }));
    }

    private static void AssertModels(YdrFile ydr, string high, string low)
    {
        Assert.Equal(high, Describe(ydr.Drawable.DrawableModels?.High));
        Assert.Equal("", Describe(ydr.Drawable.DrawableModels?.Med));
        Assert.Equal(low, Describe(ydr.Drawable.DrawableModels?.Low));
        Assert.Null(ydr.Drawable.DrawableModels?.Extra);
    }

    /// <summary>Checks the models as loaded, after saving, and after a round trip through XML.</summary>
    private static void AssertSurvives(YdrFile ydr, string high, string low)
    {
        AssertModels(ydr, high, low);
        ydr.Drawable.BuildVertexDecls();

        var saved = Reload(ydr);
        AssertModels(saved, high, low);
        Assert.Empty(saved.LoadWarnings);
        AssertModels(Reload(saved), high, low);

        AssertModels(Reload(XmlYdr.GetYdr(YdrXml.GetXml(ydr))), high, low);
    }

    // Like des_bridge_root.ydr: the name's pointer (at 0xA8) is a small number in this version.
    [Theory]
    [InlineData(164u, 0)]
    [InlineData(165u, 1)]
    public void Only_an_old_model_can_have_a_number_instead_of_a_name(uint version, int warnings)
    {
        var ydr = Load((data, _) => BitConverter.GetBytes(0x840ul).CopyTo(data, 0xA8), version);

        Assert.Equal(warnings, ydr.LoadWarnings.Count);
        AssertSurvives(ydr, "0,1,2 | 3 | 4,5", "6");
    }

    [Fact]
    public void A_complete_model_has_no_warnings()
    {
        var ydr = Load();

        Assert.Empty(ydr.LoadWarnings);
        AssertSurvives(ydr, "0,1,2 | 3 | 4,5", "6");
    }

    [Theory]
    [InlineData(0, "3 | 4,5")]
    [InlineData(1, "0,1,2 | 4,5")]
    [InlineData(2, "0,1,2 | 3")]
    public void Missing_models_are_removed(int index, string high)
    {
        var ydr = Load((data, d) => Clear(data, d.DrawableModels!.HighHeader.Pointer, index));

        Assert.Equal(["Removed 1 missing high detail model(s)."], ydr.LoadWarnings);
        AssertSurvives(ydr, high, "6");
    }

    [Fact]
    public void A_lod_without_any_models_left_is_removed()
    {
        var ydr = Load((data, d) =>
        {
            for (int i = 0; i < 3; i++) Clear(data, d.DrawableModels!.HighHeader.Pointer, i);
        });

        Assert.Equal(["Removed 3 missing high detail model(s)."], ydr.LoadWarnings);
        AssertSurvives(ydr, "", "6");
    }

    [Theory]
    [InlineData(0, 0, "1,2 | 3 | 4,5")]
    [InlineData(0, 1, "0,2 | 3 | 4,5")]
    [InlineData(0, 2, "0,1 | 3 | 4,5")]
    [InlineData(2, 0, "0,1,2 | 3 | 5")]
    [InlineData(2, 1, "0,1,2 | 3 | 4")]
    public void Missing_geometries_are_removed_with_their_shader_and_bounds(int model, int index, string high)
    {
        var ydr = Load((data, d) => Clear(data, d.DrawableModels!.High![model].GeometriesPointer, index));

        Assert.Equal(["Removed 1 missing geometry(s) from a model."], ydr.LoadWarnings);
        AssertSurvives(ydr, high, "6");
    }

    [Fact]
    public void A_model_without_any_geometries_left_can_be_saved()
    {
        var ydr = Load((data, d) => Clear(data, d.DrawableModels!.High![1].GeometriesPointer, 0));

        Assert.Single(ydr.LoadWarnings);
        AssertSurvives(ydr, "0,1,2 |  | 4,5", "6");
    }

    [Fact]
    public void Unused_capacity_is_not_read_as_models()
    {
        var ydr = Load((data, d) =>
        {
            Clear(data, d.DrawableModels!.HighHeader.Pointer, 2);
            BitConverter.GetBytes((ushort)2).CopyTo(data, (int)(d.DrawableModelsHighPointer - SystemBase) + 8);
        });

        Assert.Empty(ydr.LoadWarnings);
        AssertSurvives(ydr, "0,1,2 | 3", "6");
    }

    [Fact]
    public void Missing_shaders_keep_their_place()
    {
        var ydr = Load((data, d) => Clear(data, d.ShaderGroup!.ShadersPointer, 1));

        Assert.Equal(["Shader 1 is missing."], ydr.LoadWarnings);
        foreach (var file in new[] { ydr, Reload(ydr), Reload(XmlYdr.GetYdr(YdrXml.GetXml(ydr))) })
        {
            AssertModels(file, "0,1,2 | 3 | 4,5", "6");
            var shaders = file.Drawable.ShaderGroup!.Shaders!.DataItems!;
            Assert.Equal([1], Enumerable.Range(0, 7).Where(i => shaders[i] is null));
            Assert.Null(file.Drawable.DrawableModels!.High![0].Geometries![1].Shader);
            Assert.Same(shaders[2], file.Drawable.DrawableModels.High[0].Geometries![2].Shader);
        }
    }

    [Fact]
    public void A_model_that_cannot_be_read_reports_why()
    {
        // This used to give a file without a drawable in release builds. The address is in neither part of the file.
        Assert.ThrowsAny<Exception>(() => Load((data, d) =>
            BitConverter.GetBytes(0x10ul).CopyTo(data, (int)(d.DrawableModels!.HighHeader.Pointer - SystemBase))));
    }
}
