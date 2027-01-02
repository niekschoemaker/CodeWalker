using System.Numerics;
using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Core.Tests;

/// <summary>Generates a nav mesh from the collision of the game, and compares it with the one in the game.</summary>
public class NavMeshGameTests
{
    private static List<YnvPoly> GetPolygons(YnvFile ynv) => ynv.Polys!.Where(p => p.Vertices is { Length: > 2 }).ToList();

    private static bool Covers(List<YnvPoly> polygons, Vector3 pos) => polygons.Any(p =>
    {
        if (Math.Abs(p.Position.Z - pos.Z) > 10) return false;
        var vertices = p.Vertices;
        var normal = Vector3.Zero; //of the whole polygon, as some corners are on a straight line
        for (int i = 2; i < vertices.Length; i++) normal += Vector3.Cross(vertices[i - 1] - vertices[0], vertices[i] - vertices[0]);
        normal = Vector3.Normalize(normal);
        for (int i = 0; i < vertices.Length; i++)
        {
            var (a, b) = (vertices[i], vertices[(i + 1) % vertices.Length]);
            if ((b.X - a.X) * (pos.Y - a.Y) - (b.Y - a.Y) * (pos.X - a.X) < 0) return false;
        }
        return Math.Abs(normal.Z) > 0.1f && Math.Abs(Vector3.Dot(pos - vertices[0], normal) / normal.Z) < 1.5f;
    });

    [Fact, Trait("Category", "GameData")]
    public void Generated_area_looks_like_the_one_in_the_game()
    {
        GameData.Require();
        var settings = TestSettings.Current;
        var originalInstance = GameFileCache.Instance;
        try
        {
            var cache = new GameFileCache(1024 * 1024 * 1024, 60, settings.GtaPath!, settings.IsEnhanced, "", false, "", _ => { })
            {
                EnableDlc = true, LoadPeds = false, LoadVehicles = false, LoadAudio = false, BuildExtendedJenkIndex = false, DoFullStringIndex = false,
            };
            cache.Init();
            var space = new Space();
            space.Init(cache);
            var water = new Water();
            water.Init(cache);
            var loader = new NavMeshCollisionLoader(space, cache, water);

            //a part of Sandy Shores, with houses, fences and roads
            var cell = Assert.Single(NavMeshGenerator.GetCells(space.NavGrid, new(1700, 3700), new(1701, 3701)));
            var roads = new NavMeshRoads(space.NodeGrid.Cells.Cast<SpaceNodeGridCell>().Select(c => c.Ynd).Where(ynd => ynd != null));
            var result = new NavMeshGenerator(space.NavGrid) { IsRoad = roads.IsRoad }
                .Generate([cell], loader.GetCollision, c => c.YnvEntry == null ? null : cache.RpfMan.GetFile<YnvFile>(c.YnvEntry));

            Assert.Empty(loader.Errors);
            var generated = GetPolygons(Assert.Single(result.Generated));
            var original = GetPolygons(cache.RpfMan.GetFile<YnvFile>(cell.YnvEntry)!);
            var covered = original.Count(p => Covers(generated, p.Position));
            Assert.True(covered > original.Count * 0.85, $"covers {covered} of the {original.Count} polygons");
            Assert.Contains(generated, p => p.B18_IsRoad);
            Assert.Contains(generated, p => !p.B18_IsRoad);

            //and it's the same after saving
            var loaded = new YnvFile();
            loaded.Load(result.Generated[0].Save());
            Assert.Equal(generated.Count, GetPolygons(loaded).Count);
        }
        finally
        {
            GameFileCache.Instance = originalInstance;
        }
    }
}
