using System.Numerics;
using CodeWalker.GameFiles;
using CodeWalker.World;
using Xunit;

namespace CodeWalker.Core.Tests;

public class NavMeshGeneratorTests
{
    private const uint None = 0x3FFF;
    private readonly SpaceNavGrid grid = new();

    private static readonly BoundMaterial_s Footpath = new() { Flags = EBoundMaterialFlags.FLAG_WALKABLE_PATH };
    private static readonly BoundMaterial_s NoNavMesh = new() { Flags = EBoundMaterialFlags.FLAG_NO_NAVMESH };

    //cells of 150 m, the first one here is from 0, 0 to 150, 150
    private NavMeshResult Generate(Vector2 max, Action<NavMeshCollision> addCollision, Func<SpaceNavGridCell, YnvFile?>? getExisting = null)
    {
        var generator = new NavMeshGenerator(grid, new NavMeshOptions { CellSize = 0.5f });
        return generator.Generate(NavMeshGenerator.GetCells(grid, Vector2.Zero, max), (areaMin, areaMax) =>
        {
            var collision = new NavMeshCollision();
            collision.SetArea(areaMin, areaMax);
            addCollision(collision);
            return collision;
        }, getExisting ?? (_ => null), cancellation: TestContext.Current.CancellationToken);
    }

    private static void AddFloor(NavMeshCollision collision, float x1, float y1, float x2, float y2, float z, BoundMaterial_s material = default, float slopeX = 0)
    {
        var a = new Vector3(x1, y1, z);
        var b = new Vector3(x2, y1, z + (x2 - x1) * slopeX);
        var c = new Vector3(x2, y2, z + (x2 - x1) * slopeX);
        var d = new Vector3(x1, y2, z);
        collision.AddTriangle(a, b, c, material);
        collision.AddTriangle(a, c, d, material);
    }

    private static YnvFile Reload(YnvFile ynv)
    {
        var loaded = new YnvFile();
        loaded.Load(ynv.Save());
        return loaded;
    }

    private static float GetArea(YnvPoly poly)
    {
        var area = 0.0f;
        for (int i = 2; i < poly.Vertices.Length; i++)
        {
            var a = poly.Vertices[i - 1] - poly.Vertices[0];
            var b = poly.Vertices[i] - poly.Vertices[0];
            area += (a.X * b.Y - a.Y * b.X) * 0.5f;
        }
        return area;
    }

    private static YnvPoly? FindPoly(YnvFile ynv, float x, float y, float z) => NavMeshGenerator.FindPoly(ynv.Polys, new Vector3(x, y, z), 0.3f);

    /// <summary>Checks that all polygons are convex, and that their edges lead to a polygon that leads back.</summary>
    private static void CheckPolygons(params YnvFile[] ynvs)
    {
        var areas = ynvs.ToDictionary(ynv => (uint)ynv.AreaID);
        foreach (var ynv in ynvs)
        {
            foreach (var poly in ynv.Polys)
            {
                Assert.True(GetArea(poly) > 0);
                Assert.InRange(poly.Vertices.Length, 3, 15);
                for (int i = 0; i < poly.Vertices.Length; i++)
                {
                    var a = poly.Vertices[i];
                    var b = poly.Vertices[(i + 1) % poly.Vertices.Length];
                    var c = poly.Vertices[(i + 2) % poly.Vertices.Length];
                    var cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    Assert.True(cross >= -0.01f * Vector3.Distance(a, c), "convex");

                    var edge = poly.Edges[i];
                    if (edge.PolyID1 == None || GetLinkType(edge) != 0) continue; //climbing and dropping can be one way
                    var other = areas[edge.AreaID1].Polys[(int)edge.PolyID1];
                    Assert.Contains(other.Edges, back => back.PolyID1 == poly.Index && back.AreaID1 == ynv.AreaID);
                }
            }
        }
    }

    private static uint GetLinkType(YnvEdge edge) => edge.Poly1Unk2 | ((edge.Poly1Unk3 & 1) << 2);

    private static void AddWall(NavMeshCollision collision, float x1, float y1, float x2, float y2, float z, float height)
    {
        Vector3[] corners = [new(x1, y1, z), new(x2, y1, z), new(x2, y2, z), new(x1, y2, z)];
        for (int i = 0; i < 4; i++)
        {
            var (a, b, up) = (corners[i], corners[(i + 1) % 4], new Vector3(0, 0, height));
            collision.AddTriangle(a, b, b + up, NoNavMesh);
            collision.AddTriangle(a, b + up, a + up, NoNavMesh);
        }
        AddFloor(collision, x1, y1, x2, y2, z + height, NoNavMesh);
    }

    /// <summary>Two floors with a wall between them.</summary>
    private YnvFile GenerateWithWall(float wallHeight, float secondFloor) => Reload(Assert.Single(Generate(new Vector2(150), collision =>
    {
        AddFloor(collision, 20, 20, 40, 40, 20);
        AddFloor(collision, 40, 20, 60, 40, 20 + secondFloor);
        AddWall(collision, 39.9f, 20, 40.1f, 40, 20 + Math.Min(secondFloor, 0), wallHeight + Math.Max(-secondFloor, 0));
    }).Generated));

    private static uint[] GetLinks(YnvFile ynv, bool fromLeft) => ynv.Polys.Where(poly => poly.Vertices.Average(v => v.X) < 40 == fromLeft)
        .SelectMany(poly => poly.Edges).Where(edge => edge.PolyID1 != None && GetLinkType(edge) != 0)
        .Where(edge => ynv.Polys[(int)edge.PolyID1].Vertices.Average(v => v.X) < 40 != fromLeft).Select(GetLinkType).Distinct().ToArray();

    [Theory]
    [InlineData(0.9f, 0.0f, 2u, 2u)] //a low fence
    [InlineData(2.5f, 0.0f, 4u, 4u)] //a high one
    [InlineData(4.5f, 0.0f, null, null)] //too high
    [InlineData(0.0f, -2.5f, 6u, 4u)] //down from a ledge, and up again
    [InlineData(0.0f, -6.0f, 6u, null)]
    [InlineData(0.0f, -12.0f, null, null)]
    public void Peds_can_climb_and_drop(float wallHeight, float secondFloor, uint? there, uint? back)
    {
        var ynv = GenerateWithWall(wallHeight, secondFloor);

        CheckPolygons(ynv);
        Assert.Equal(there is { } type ? [type] : [], GetLinks(ynv, true));
        Assert.Equal(back is { } type2 ? [type2] : [], GetLinks(ynv, false));
        var links = ynv.Polys.SelectMany(poly => poly.Edges).Where(edge => edge.PolyID1 != None && GetLinkType(edge) != 0);
        Assert.All(links, edge => Assert.Equal(secondFloor < -3.5f, (edge.Poly2Unk3 & 2) != 0)); //a high drop
    }

    [Theory] //maps where Recast gives both sides of a border different corners
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(17)]
    [InlineData(18)]
    [InlineData(19)]
    [InlineData(24)]
    public void Polygons_that_touch_are_connected(int seed)
    {
        //steps, slopes and walls all over the place, on different kinds of ground
        var random = new Random(seed);
        var result = Generate(new Vector2(150), collision =>
        {
            AddFloor(collision, 10, 10, 140, 140, 0);
            for (int i = 0; i < 150; i++)
            {
                var center = new Vector3(20 + random.NextSingle() * 110, 20 + random.NextSingle() * 110, 0);
                var (sin, cos) = MathF.SinCos(random.NextSingle() * MathF.Tau);
                var along = new Vector3(cos, sin, 0) * (1 + random.NextSingle() * 6);
                var side = new Vector3(-sin, cos, 0) * (0.3f + random.NextSingle() * 3);
                var wall = random.Next(4) == 0;
                var material = wall ? NoNavMesh : (random.Next(2) == 0) ? Footpath : default;
                var bottom = new Vector3(0, 0, wall ? 2.0f : random.NextSingle() * 0.4f);
                var top = new Vector3(0, 0, wall ? 2.0f : random.NextSingle() * 1.5f);
                collision.AddTriangle(center - along - side + bottom, center + along - side + top, center + along + side + top, material);
                collision.AddTriangle(center - along - side + bottom, center + along + side + top, center - along + side + bottom, material);
            }
        });

        var ynv = Reload(Assert.Single(result.Generated));
        CheckPolygons(ynv);
        foreach (var poly in ynv.Polys)
        {
            for (int i = 0; i < poly.Edges.Length; i++)
            {
                var a = poly.Vertices[i];
                var b = poly.Vertices[(i + 1) % poly.Vertices.Length];
                if (poly.Edges[i].PolyID1 != None && GetLinkType(poly.Edges[i]) == 0 || Vector3.Distance(a, b) < 0.5f) continue;
                var behind = (a + b) * 0.5f + Vector3.Normalize(new Vector3(b.Y - a.Y, a.X - b.X, 0)) * 0.1f;
                var other = NavMeshGenerator.FindPoly(ynv.Polys, behind, 0.1f, 0);
                Assert.True(other == null || other == poly, $"polygon {poly.Index} isn't connected to {other?.Index} at {behind}");
            }
        }
    }

    [Fact]
    public void Flat_ground_becomes_one_polygon_with_room_to_the_edges()
    {
        var result = Generate(new Vector2(150), collision => AddFloor(collision, 20, 20, 60, 50, 10));

        var ynv = Reload(Assert.Single(result.Generated));
        Assert.Equal("navmesh[120][120]", result.Generated[0].Name);
        Assert.Empty(result.ChangedNeighbours);
        var poly = Assert.Single(ynv.Polys);
        Assert.InRange(GetArea(poly), 38 * 28, 40 * 30);
        Assert.All(poly.Vertices, v => Assert.Equal(10.0f, v.Z, 0.02f));
        Assert.All(poly.Edges, edge => Assert.Equal(None, edge.PolyID1));
        Assert.True(poly.B01_AvoidUnk); //large
    }

    [Fact]
    public void Walls_leave_a_hole()
    {
        var result = Generate(new Vector2(150), collision =>
        {
            AddFloor(collision, 20, 20, 60, 60, 0);
            AddFloor(collision, 35, 35, 45, 45, 1.2f); //too high to step on, and too low to walk under
            foreach (var (a, b) in new[] { (new Vector3(35, 35, 0), new Vector3(45, 35, 0)), (new Vector3(45, 35, 0), new Vector3(45, 45, 0)), (new Vector3(45, 45, 0), new Vector3(35, 45, 0)), (new Vector3(35, 45, 0), new Vector3(35, 35, 0)) })
            {
                var up = new Vector3(0, 0, 1.2f);
                collision.AddTriangle(a, b, b + up, default);
                collision.AddTriangle(a, b + up, a + up, default);
            }
        });

        var ynv = Reload(Assert.Single(result.Generated));
        CheckPolygons(ynv);
        Assert.Null(FindPoly(ynv, 40, 40, 0));
        Assert.NotNull(FindPoly(ynv, 40, 40, 1.2f));
        Assert.NotNull(FindPoly(ynv, 40, 30, 0));
        Assert.NotNull(FindPoly(ynv, 50, 50, 0));
    }

    [Fact]
    public void Materials_and_slopes_set_the_flags()
    {
        var result = Generate(new Vector2(150), collision =>
        {
            AddFloor(collision, 20, 20, 30, 40, 0);
            AddFloor(collision, 30, 20, 40, 40, 0, Footpath);
            AddFloor(collision, 40, 20, 50, 40, 0, NoNavMesh);
            AddFloor(collision, 60, 20, 70, 40, 0, slopeX: 1.2f); //50 degrees
            AddFloor(collision, 80, 20, 85, 40, 0, slopeX: 3.0f); //72 degrees
            AddFloor(collision, 100, 20, 120, 40, -5);
            AddFloor(collision, 120, 20, 140, 40, -0.3f);
            collision.AddWater(100, 20, 140, 40, 0);
        });

        var ynv = Reload(Assert.Single(result.Generated));
        CheckPolygons(ynv);
        var ground = FindPoly(ynv, 25, 30, 0);
        Assert.NotNull(ground);
        Assert.False(ground.B02_IsFootpath || ground.B06_SteepSlope || ground.B07_IsWater);
        Assert.True(FindPoly(ynv, 35, 30, 0)?.B02_IsFootpath);
        Assert.Null(FindPoly(ynv, 45, 30, 0));
        Assert.True(FindPoly(ynv, 65, 30, 6)?.B06_SteepSlope);
        Assert.Null(FindPoly(ynv, 82.5f, 30, 7.5f));
        Assert.Null(FindPoly(ynv, 110, 30, -5)); //the bottom
        var deep = FindPoly(ynv, 110, 30, 0);
        Assert.True(deep?.B07_IsWater);
        Assert.False(deep?.B21_IsShallowWater);
        Assert.True(FindPoly(ynv, 130, 30, -0.3f)?.B21_IsShallowWater);
    }

    [Fact]
    public void Water_under_land_is_skipped()
    {
        var result = Generate(new Vector2(150), collision =>
        {
            AddFloor(collision, 20, 20, 60, 60, 10);
            collision.AddWater(20, 20, 60, 60, 0);
        });

        var ynv = Assert.Single(result.Generated);
        Assert.NotEmpty(ynv.Polys);
        Assert.DoesNotContain(ynv.Polys, poly => poly.B07_IsWater);
    }

    [Fact]
    public void Areas_are_joined_at_their_border()
    {
        var result = Generate(new Vector2(300, 150), AddHills);

        Assert.Equal(2, result.Generated.Count);
        var left = Reload(result.Generated[0]);
        var right = Reload(result.Generated[1]);
        CheckPolygons(left, right);

        var joined = left.Polys.SelectMany(poly => poly.Edges.Select((edge, i) => (poly, edge, i))).Where(item => item.edge.PolyID1 != None && item.edge.AreaID1 == right.AreaID).ToList();
        Assert.Equal(100.0f, joined.Sum(item => Math.Abs(item.poly.Vertices[item.i].Y - item.poly.Vertices[(item.i + 1) % item.poly.Vertices.Length].Y)), 3.0f);
        Assert.All(joined, item => Assert.True(item.poly.B19_IsCellEdge));
    }

    [Fact]
    public void Polygons_follow_the_ground()
    {
        var result = Generate(new Vector2(150), AddHills);

        var ynv = Reload(Assert.Single(result.Generated));
        CheckPolygons(ynv);
        Assert.InRange(ynv.Polys.Count, 10, 2000);
        Assert.All(ynv.Polys.SelectMany(poly => poly.Vertices), v => Assert.Equal(GetHillHeight(v.X, v.Y), v.Z, 0.15f));
    }

    [Fact]
    public void Existing_neighbours_are_joined_to_the_new_area()
    {
        var before = Generate(new Vector2(300, 150), AddHills);
        var files = before.Generated.ToDictionary(ynv => ynv.AreaID, Reload);
        var right = grid.GetCell(new Vector3(200, 50, 0));
        var stale = files[right.ID].Polys.SelectMany(poly => poly.Edges).Count(edge => edge.PolyID1 != None && edge.AreaID1 != right.ID);
        Assert.NotEqual(0, stale);

        //the same ground with a hole at the border, so the ids of the polygons change
        var result = Generate(new Vector2(150), collision => AddHills(collision, (x, y) => x > 140 && y > 60 && y < 80), cell => files.GetValueOrDefault(cell.ID));

        var left = Reload(Assert.Single(result.Generated));
        var changed = Assert.Single(result.ChangedNeighbours);
        Assert.Equal(right.ID, changed.AreaID);
        var neighbour = Reload(changed);
        var linked = 0;
        foreach (var poly in neighbour.Polys)
        {
            for (int i = 0; i < poly.Edges.Length; i++)
            {
                if (poly.Edges[i].PolyID1 == None || poly.Edges[i].AreaID1 == right.ID) continue;
                var middle = (poly.Vertices[i] + poly.Vertices[(i + 1) % poly.Vertices.Length]) * 0.5f;
                Assert.Equal(150.0f, middle.X, 0.01f);
                Assert.False(middle.Y > 61 && middle.Y < 79, "joined to the hole");
                var target = left.Polys[(int)poly.Edges[i].PolyID1];
                Assert.InRange(middle.Y, target.Vertices.Min(v => v.Y) - 0.01f, target.Vertices.Max(v => v.Y) + 0.01f);
                Assert.Contains(target.Vertices, v => Math.Abs(v.X - 150.0f) < 0.01f);
                linked++;
            }
        }
        Assert.NotEqual(0, linked);
    }

    [Fact]
    public void Composite_children_that_peds_do_not_hit_are_skipped()
    {
        var solid = CreateBox(new Vector3(0, 0, 0), EBoundCompositeFlags.MAP_DYNAMIC, EBoundCompositeFlags.PED);
        var bulletsOnly = CreateBox(new Vector3(0, 0, 5), EBoundCompositeFlags.MAP_WEAPON, EBoundCompositeFlags.PROJECTILE);
        var bush = CreateBox(new Vector3(0, 0, 10), EBoundCompositeFlags.FOLIAGE, EBoundCompositeFlags.PED);
        var composite = new BoundComposite { Children = new ResourcePointerArray64<Bounds> { DataItems = [solid, bulletsOnly, null, bush] } };

        var collision = new NavMeshCollision();
        collision.AddBounds(composite, Matrix4x4.CreateTranslation(100, 0, 0));

        Assert.Equal(12, collision.TriangleCount);
        Assert.Equal(new Vector3(99, -1, -1), collision.Vertices.Aggregate(Vector3.Min));
        Assert.Equal(new Vector3(101, 1, 1), collision.Vertices.Aggregate(Vector3.Max));
        for (int i = 0; i < collision.Vertices.Count; i += 3) //the sides face outwards
        {
            var normal = Vector3.Cross(collision.Vertices[i + 1] - collision.Vertices[i], collision.Vertices[i + 2] - collision.Vertices[i]);
            Assert.True(Vector3.Dot(normal, collision.Vertices[i] - new Vector3(100, 0, 0)) > 0);
        }
    }

    private static BoundBox CreateBox(Vector3 center, EBoundCompositeFlags type, EBoundCompositeFlags hits) => new()
    {
        BoxMin = center - Vector3.One,
        BoxMax = center + Vector3.One,
        CompositeFlags1 = new BoundCompositeChildrenFlags { Flags1 = type, Flags2 = hits },
    };

    private static float GetHillHeight(float x, float y) => MathF.Sin(x * 0.15f) * 1.5f + MathF.Cos(y * 0.1f) * 2.0f;

    private static void AddHills(NavMeshCollision collision) => AddHills(collision, null);
    private static void AddHills(NavMeshCollision collision, Func<float, float, bool>? hole)
    {
        for (int y = 20; y < 120; y += 2)
        {
            for (int x = 20; x < 280; x += 2)
            {
                if (hole != null && hole(x + 1, y + 1)) continue;
                Vector3 Vertex(int vx, int vy) => new(vx, vy, GetHillHeight(vx, vy));
                collision.AddTriangle(Vertex(x, y), Vertex(x + 2, y), Vertex(x + 2, y + 2), default);
                collision.AddTriangle(Vertex(x, y), Vertex(x + 2, y + 2), Vertex(x, y + 2), default);
            }
        }
    }
}
