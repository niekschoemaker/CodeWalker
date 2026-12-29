using System.Xml;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>Saving PSO and RSC metadata from XML.</summary>
public class MetaSavingTests
{
    [Fact, Trait("Category", "GameData")]
    public void Pso_files_are_the_same_after_exporting_and_importing()
    {
        var data = GameData.Require();
        var format = new GameFormat("_manifest.ymf", typeof(YmfFile), n => n == "_manifest.ymf");
        foreach (var entry in data.Sample(format, 25, 0))
        {
            var original = entry.File.ExtractFile(entry);
            var doc = new XmlDocument();
            doc.LoadXml(MetaXml.GetXml(entry, original, out _));
            Assert.Equal(original, XmlMeta.GetData(doc, MetaFormat.PSO, "", entry));
        }
    }

    [Fact]
    public void Text_is_escaped() => Assert.Equal("a &lt;b&gt; &amp; c", MetaXml.XmlEscape("a <b> & c"));

    [Theory, InlineData(FragJointType.DOF1), InlineData(FragJointType.DOF3)]
    public void Joints_know_their_type(FragJointType type) => Assert.Equal(type, FragPhysJointType.Create(type).Type);
}
