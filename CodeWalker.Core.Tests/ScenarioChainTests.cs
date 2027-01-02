using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Core.Tests;

public class ScenarioChainTests
{
    [Fact]
    public void Rebuilding_chains_drops_broken_edges_and_renumbers_the_rest()
    {
        var nodes = Enumerable.Range(0, 4).Select(_ => new MCScenarioChainingNode()).ToArray();
        MCScenarioChainingEdge Edge(MCScenarioChainingNode from, MCScenarioChainingNode? to) => new() { NodeFrom = from, NodeTo = to! };
        var deleted = new MCScenarioChainingNode();
        var broken = Edge(nodes[0], deleted);
        var broken2 = Edge(nodes[0], null);
        var first = Edge(nodes[3], nodes[1]);
        var second = Edge(nodes[1], nodes[2]);
        var region = new MCScenarioPointRegion();
        region.Paths = new MCScenarioChainingGraph(region)
        {
            Nodes = nodes,
            Edges = [broken, second, broken2, first],
            Chains = [new() { Edges = [broken] }, new() { Edges = [broken2, first, second] }],
        };

        new ScenarioRegion { Region = region }.RebuildChains();

        var paths = region.Paths;
        Assert.Equal(4, paths.Nodes.Length); // a node without edges is kept
        Assert.Equal([second, first], paths.Edges);
        Assert.Equal([(1, 2), (3, 1)], paths.Edges.Select(e => ((int)e.NodeIndexFrom, (int)e.NodeIndexTo)));
        var chain = Assert.Single(paths.Chains);
        Assert.Equal([1, 0], chain.EdgeIds.Select(i => (int)i));
        Assert.Equal([false, true, true, false], nodes.Select(n => n.HasIncomingEdges));
        Assert.Equal([false, true, false, true], nodes.Select(n => n.HasOutgoingEdges));
    }
}
