using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class Gen9ConversionTests
{
    [Theory]
    [InlineData(0x7755555555996996ul)] //GTAV1, Float2 texcoords
    [InlineData(0x7755555551996996ul)] //the same with Half2 as the first texcoord
    public void Vertex_component_types_survive_the_conversion(ulong types)
    {
        var declaration = new VertexDeclaration { Types = (VertexDeclarationTypes)types, Flags = (uint)VertexType.Default };
        declaration.UpdateCountAndStride();

        var result = VertexDeclarationG9.FromLegacyDeclaration(declaration).GetLegacyDeclaration();

        Assert.Equal(declaration.Flags, result.Flags);
        Assert.Equal(declaration.Stride, result.Stride);
        Assert.Equal(declaration.GetComponentType(6), result.GetComponentType(6));
    }

    [Fact]
    public void Short_mip_chains_are_padded_before_the_layout()
    {
        var texture = new Texture
        {
            Name = "test", Width = 16, Height = 16, Depth = 1, Levels = 5, Format = TextureFormat.D3DFMT_DXT1,
            Data = new TextureData { FullData = [.. Enumerable.Repeat((byte)7, 128 + 32)] }, //only 2 of the 5 levels
        };

        texture.EnsureGen9();

        Assert.True(texture.Data.FullData.Length >= 128 + 32 + 8 + 8 + 8);
        Assert.All(texture.Data.FullData[..160], b => Assert.Equal(7, b));
        Assert.All(texture.Data.FullData[160..], b => Assert.Equal(0, b));
        var size = texture.Data.FullData.Length;
        texture.EnsureGen9();
        Assert.Equal(size, texture.Data.FullData.Length);
    }

    [Theory]
    [InlineData(TextureFormat.D3DFMT_DXT1, 0x00260208u)]
    [InlineData(TextureFormat.D3DFMT_A8R8G8B8, 0x00260228u)]
    public void Only_uncompressed_textures_become_render_targets(TextureFormat format, uint flags)
    {
        var texture = new Texture { Name = "script_rt_test", Width = 4, Height = 4, Depth = 1, Levels = 1, Format = format };
        texture.EnsureGen9();
        Assert.Equal(flags, (uint)texture.G9_Flags);
    }
}
