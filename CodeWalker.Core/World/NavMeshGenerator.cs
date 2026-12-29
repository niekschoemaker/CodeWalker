using CodeWalker.Core.GameFiles.FileTypes.Builders;
using CodeWalker.GameFiles;
using CodeWalker.Mathematics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Recast;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace CodeWalker.World;

/// <summary>
/// Settings for <see cref="NavMeshGenerator"/>. Distances are in meters.
/// </summary>
public sealed class NavMeshOptions
{
    /// <summary>Size of the grid that the collision is sampled with. Smaller is more accurate and slower. A smaller one is used when that's needed for the slope.</summary>
    public float CellSize { get; set; } = 0.25f;
    /// <summary>Distance that is kept from walls and drops.</summary>
    public float AgentRadius { get; set; } = 0.35f;
    /// <summary>Space that a ped needs above the ground.</summary>
    public float AgentHeight { get; set; } = 1.8f;
    /// <summary>Highest step that a ped can walk up.</summary>
    public float MaxStep { get; set; } = 0.5f;
    /// <summary>Ground that is steeper than this (in degrees) is marked as too steep to walk on.</summary>
    public float SteepSlope { get; set; } = 42.0f;
    /// <summary>Ground that is steeper than this (in degrees) is left out.</summary>
    public float MaxSlope { get; set; } = 60.0f;
    /// <summary>How far a polygon can be above or below the ground.</summary>
    public float HeightError { get; set; } = 0.1f;
    /// <summary>Separate pieces with a smaller area than this (in square meters) are left out.</summary>
    public float MinIslandArea { get; set; } = 6.0f;
    /// <summary>Whether to add the links that peds use to climb over things, and to drop down from them.</summary>
    public bool ClimbLinks { get; set; } = true;
}

/// <summary>What <see cref="NavMeshGenerator.Generate"/> made.</summary>
public sealed class NavMeshResult
{
    /// <summary>The new nav meshes. Areas without any walkable ground are left out.</summary>
    public List<YnvFile> Generated { get; } = new List<YnvFile>();
    /// <summary>Existing nav meshes around the new ones, whose edges were changed to join them. These have to be saved too.</summary>
    public List<YnvFile> ChangedNeighbours { get; } = new List<YnvFile>();
    public int PolygonCount => Generated.Sum(ynv => ynv.Polys.Count);
}

/// <summary>
/// Generates nav meshes from collision. The walkable ground is found with Recast (DotRecast). Its triangles are then moved
/// onto the collision, joined at the borders of the nav mesh areas, and merged into larger convex polygons.
/// </summary>
public sealed class NavMeshGenerator
{
    //areas for Recast. The highest one wins when surfaces are at about the same height.
    private const int AreaSteep = 1;
    private const int AreaGround = 2;
    private const int AreaFootpath = 3;
    private const int AreaShallowWater = 4;
    private const int AreaWater = 5;

    private const int MaxPolygonVertices = 15; //the most in the game's own files
    private const int MaxPolygons = 0x3FFF - 1; //the poly ids have 14 bits and the last one means none
    private const float ConvexError = 0.002f;
    private const float EdgeError = 0.03f;
    private const float WeldDistance = 0.15f;
    private const float ClearanceStep = 0.25f;

    private readonly NavMeshOptions options;
    private readonly float cellSize;
    private readonly int gridSize;
    private readonly SpaceNavGrid grid;

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly Dictionary<(int, int), List<Vector3>> removedEdgePoints = new Dictionary<(int, int), List<Vector3>>();

    /// <summary>Whether a position on the ground is part of a road.</summary>
    public Func<Vector3, bool>? IsRoad { get; set; }

    public NavMeshGenerator(SpaceNavGrid grid, NavMeshOptions? options = null)
    {
        this.grid = grid;
        this.options = options ?? new NavMeshOptions();
        var slopeCellSize = this.options.MaxStep / MathF.Tan(Math.Clamp(this.options.MaxSlope, 1.0f, 89.0f) * MathF.PI / 180.0f); //with larger ones a slope would become too high steps
        gridSize = Math.Clamp((int)Math.Ceiling(grid.CellSize / Math.Min(this.options.CellSize, Math.Max(slopeCellSize, 0.15f)) - 0.01f), 75, 3000);
        cellSize = grid.CellSize / gridSize;
    }

    /// <summary>The nav mesh areas that overlap a rectangle.</summary>
    public static List<SpaceNavGridCell> GetCells(SpaceNavGrid grid, Vector2 min, Vector2 max)
    {
        var first = grid.GetCellPos(new Vector3(Vector2.Min(min, max), 0));
        var last = grid.GetCellPos(new Vector3(Vector2.Max(min, max) - new Vector2(0.01f), 0));
        var cells = new List<SpaceNavGridCell>();
        for (int y = first.Y; y <= last.Y; y++)
        {
            for (int x = first.X; x <= last.X; x++)
            {
                cells.Add(grid.Cells[x, y]);
            }
        }
        return cells;
    }

    /// <summary>The box that collision is needed for to generate a cell.</summary>
    public void GetCollisionArea(SpaceNavGridCell cell, out Vector3 min, out Vector3 max)
    {
        var margin = new Vector3((GetBorderSize() + 1) * cellSize, (GetBorderSize() + 1) * cellSize, 0);
        min = grid.GetCellMin(cell) - margin - new Vector3(0, 0, 10000);
        max = grid.GetCellMax(cell) + margin + new Vector3(0, 0, 10000);
    }

    /// <param name="cells">The areas to generate, from <see cref="GetCells"/>.</param>
    /// <param name="getCollision">Gets the collision in a box. Is called from several threads.</param>
    /// <param name="getExisting">Gets the current nav mesh of a cell or null. Neighbours that are returned here get changed.</param>
    public NavMeshResult Generate(IReadOnlyCollection<SpaceNavGridCell> cells, Func<Vector3, Vector3, NavMeshCollision> getCollision, Func<SpaceNavGridCell, YnvFile?> getExisting, Action<string>? updateStatus = null, CancellationToken cancellation = default)
    {
        vertices.Clear();
        removedEdgePoints.Clear();

        var tiles = cells.Select(cell => new Tile { Cell = cell, Min = grid.GetCellMin(cell) }).ToList();
        var done = 0;
        updateStatus?.Invoke($"Finding walkable ground... (0/{tiles.Count})");
        Parallel.ForEach(tiles, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 6), CancellationToken = cancellation }, tile =>
        {
            GetCollisionArea(tile.Cell, out var min, out var max);
            tile.Ground = new GroundLookup(getCollision(min, max), min, max, options.MaxSlope);
            BuildTile(tile, cancellation);
            updateStatus?.Invoke($"Finding walkable ground... ({Interlocked.Increment(ref done)}/{tiles.Count})");
        });

        foreach (var tile in tiles)
        {
            AddTile(tile);
        }

        updateStatus?.Invoke("Joining areas...");
        var tilesByPos = tiles.ToDictionary(tile => (tile.Cell.X, tile.Cell.Y));
        var borders = JoinTiles(tiles, tilesByPos, getExisting);
        JoinSeams(tiles);

        for (int pass = 1; pass <= 4; pass++)
        {
            cancellation.ThrowIfCancellationRequested();
            updateStatus?.Invoke($"Merging polygons... ({pass}/4)");
            Parallel.ForEach(tiles, new ParallelOptions { CancellationToken = cancellation }, tile => MergeFaces(tile));
            RemoveEdgeVertices(tiles);
        }

        updateStatus?.Invoke("Building nav meshes...");
        cancellation.ThrowIfCancellationRequested();
        RemoveIslands(tiles, borders);
        return BuildYnvs(tiles, borders, getExisting);
    }


    private int GetBorderSize() => GetRadius() + 3;
    private int GetRadius() => (int)Math.Ceiling(options.AgentRadius / cellSize - 0.01f);

    /// <summary>
    /// Finds the walkable triangles of a cell, relative to the corner of the cell. The coordinates of Recast are (X, Z, Y).
    /// </summary>
    private void BuildTile(Tile tile, CancellationToken cancellation)
    {
        var collision = tile.Ground.Collision;
        var count = collision.TriangleCount;
        if (count == 0) return;

        var verts = new float[count * 9];
        var areas = new int[count];
        var minZ = float.MaxValue;
        var maxZ = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            areas[i] = GetArea(collision, i, tile.Ground.GetNormal(i));
            for (int j = 0; j < 3; j++)
            {
                var v = collision.Vertices[i * 3 + j] - tile.Min;
                verts[i * 9 + j * 3] = v.X;
                verts[i * 9 + j * 3 + 1] = v.Z;
                verts[i * 9 + j * 3 + 2] = v.Y;
                minZ = Math.Min(minZ, v.Z);
                maxZ = Math.Max(maxZ, v.Z);
            }
        }

        minZ -= 1.0f;
        maxZ += 1.0f;
        var heightStep = Math.Max(0.1f, (maxZ - minZ) / 8000.0f); //Recast has 13 bits for the height
        int Steps(float height) => (int)Math.Floor(height / heightStep + 0.01f);

        var border = GetBorderSize();
        var size = gridSize + border * 2;
        var margin = border * cellSize;
        var context = new RcContext();
        var solid = new RcHeightfield(size, size, new RcVec3f(-margin, minZ, -margin), new RcVec3f(size * cellSize - margin, maxZ, size * cellSize - margin), cellSize, heightStep, border);
        RcRasterizations.RasterizeTriangles(context, verts, areas, count, solid, 1);
        cancellation.ThrowIfCancellationRequested();

        FilterWater(solid, Steps(options.MaxStep));
        var agentHeight = (int)Math.Ceiling(options.AgentHeight / heightStep);
        RcFilters.FilterLowHangingWalkableObstacles(context, Steps(options.MaxStep), solid);
        RcFilters.FilterWalkableLowHeightSpans(context, agentHeight, solid);

        var compact = RcCompacts.BuildCompactHeightfield(context, agentHeight, Steps(options.MaxStep), solid);
        RcAreas.ErodeWalkableArea(context, GetRadius(), compact);
        RcRegions.BuildDistanceField(context, compact);
        cancellation.ThrowIfCancellationRequested();
        RcRegions.BuildRegions(context, compact, (int)(1.0f / (cellSize * cellSize)), (int)(20.0f / (cellSize * cellSize)));
        var contours = RcContours.BuildContours(context, compact, 1.3f, (int)(12.0f / cellSize), RcBuildContoursFlags.RC_CONTOUR_TESS_WALL_EDGES);
        var mesh = RcMeshs.BuildPolyMesh(context, contours, 6);
        if (mesh.npolys == 0) return;
        cancellation.ThrowIfCancellationRequested();
        var detail = RcMeshDetails.BuildPolyMeshDetail(context, mesh, compact, 1.5f, options.HeightError);
        if (detail == null) return;
        ReadMesh(tile, mesh, detail);
    }

    private int GetArea(NavMeshCollision collision, int index, Vector3 normal)
    {
        if (collision.Water[index]) return AreaWater;
        var flags = collision.Materials[index].Flags;
        if ((flags & EBoundMaterialFlags.FLAG_NO_NAVMESH) != 0) return 0;
        if (normal.Z < MathF.Cos(options.MaxSlope * MathF.PI / 180.0f)) return 0;
        if ((flags & EBoundMaterialFlags.FLAG_WALKABLE_PATH) != 0) return AreaFootpath;
        if (normal.Z < MathF.Cos(options.SteepSlope * MathF.PI / 180.0f) && (flags & EBoundMaterialFlags.FLAG_STAIRS) == 0) return AreaSteep;
        return AreaGround;
    }

    /// <summary>Ground just below water becomes shallow water, and deeper ground isn't walkable.</summary>
    private static void FilterWater(RcHeightfield solid, int maxDepth)
    {
        for (int i = 0; i < solid.spans.Length; i++)
        {
            var first = solid.spans[i];
            if (first != null && first.area == AreaWater && first.next != null) first.area = 0; //without a bottom it's the sea level under land

            RcSpan? previous = null;
            for (var span = first; span != null; span = span.next)
            {
                if (span.area == AreaWater && previous != null && previous.area != AreaWater)
                {
                    if (previous.area != 0 && span.smax - previous.smax <= maxDepth)
                    {
                        previous.area = AreaShallowWater;
                        previous.next = span.next;
                        continue;
                    }
                    previous.area = 0;
                }
                previous = span;
            }
        }
    }

    /// <summary>
    /// Turns the detail triangles of Recast into faces. Neighbouring polygons can have different extra points on the edge
    /// between them, so all of those are added to both.
    /// </summary>
    private void ReadMesh(Tile tile, RcPolyMesh mesh, RcPolyMeshDetail detail)
    {
        var positions = tile.Positions;
        for (int i = 0; i < mesh.nverts; i++)
        {
            positions.Add(new Vector3(mesh.verts[i * 3] * cellSize, mesh.verts[i * 3 + 2] * cellSize, mesh.bmin.Y + mesh.verts[i * 3 + 1] * mesh.ch));
        }

        var edgePoints = new Dictionary<(int, int), SortedList<int, int>>(); //by distance along the edge in mm
        var polyVertices = new int[mesh.npolys][];
        var corners = new List<int>();
        for (int p = 0; p < mesh.npolys; p++)
        {
            corners.Clear();
            for (int j = 0; j < mesh.nvp; j++)
            {
                var index = mesh.polys[p * mesh.nvp * 2 + j];
                if (index == RcRecast.RC_MESH_NULL_IDX) break;
                corners.Add(index);
            }

            var first = detail.meshes[p * 4];
            var ids = polyVertices[p] = new int[detail.meshes[p * 4 + 1]];
            for (int j = 0; j < ids.Length; j++)
            {
                if (j < corners.Count) //these are always first
                {
                    ids[j] = corners[j];
                    continue;
                }
                var v = (first + j) * 3;
                var pos = new Vector3(detail.verts[v], detail.verts[v + 2], detail.verts[v + 1]);
                ids[j] = AddDetailVertex(pos, corners);
            }
        }

        for (int p = 0; p < mesh.npolys; p++)
        {
            corners.Clear();
            for (int j = 0; j < mesh.nvp && mesh.polys[p * mesh.nvp * 2 + j] != RcRecast.RC_MESH_NULL_IDX; j++) corners.Add(mesh.polys[p * mesh.nvp * 2 + j]);
            var ids = polyVertices[p];
            var firstTri = detail.meshes[p * 4 + 2];
            var triCount = detail.meshes[p * 4 + 3];
            for (int t = firstTri; t < firstTri + triCount; t++)
            {
                var a = ids[detail.tris[t * 4]];
                var b = ids[detail.tris[t * 4 + 1]];
                var c = ids[detail.tris[t * 4 + 2]];
                if (a == b || b == c || a == c) continue;
                if (Cross2D(positions[a], positions[b], positions[c]) < 0) (b, c) = (c, b);
                var face = new Face { Area = mesh.areas[p] };
                AddEdge(face.Vertices, a, b, corners);
                AddEdge(face.Vertices, b, c, corners);
                AddEdge(face.Vertices, c, a, corners);
                tile.Faces.Add(face);
            }
        }

        for (int i = 0; i < positions.Count; i++) //onto the real ground, as the heights so far are rounded up
        {
            var pos = positions[i];
            if (tile.Ground.TryGetHeight(pos + tile.Min, options.MaxStep, out var height)) pos.Z = height - tile.Min.Z;
            positions[i] = pos;
        }

        int AddDetailVertex(Vector3 pos, List<int> corners)
        {
            for (int j = 0; j < corners.Count; j++)
            {
                var a = Math.Min(corners[j], corners[(j + 1) % corners.Count]);
                var b = Math.Max(corners[j], corners[(j + 1) % corners.Count]);
                var start = positions[a].AsVector2();
                var edge = positions[b].AsVector2() - start;
                var length = edge.Length();
                if (length < 0.01f) continue;
                var along = Vector2.Dot(pos.AsVector2() - start, edge) / length;
                if (along <= 0 || along >= length) continue;
                if (Vector2.Distance(pos.AsVector2(), start + edge * (along / length)) > 0.002f) continue;

                if (!edgePoints.TryGetValue((a, b), out var points)) edgePoints[(a, b)] = points = new SortedList<int, int>();
                var key = (int)Math.Round(along * 1000.0f);
                foreach (var near in points)
                {
                    if (Math.Abs(near.Key - key) <= 20) return near.Value;
                }
                points.Add(key, positions.Count);
                positions.Add(pos);
                return positions.Count - 1;
            }
            positions.Add(pos);
            return positions.Count - 1;
        }

        void AddEdge(List<int> face, int from, int to, List<int> corners)
        {
            face.Add(from);
            for (int j = 0; j < corners.Count; j++)
            {
                var a = Math.Min(corners[j], corners[(j + 1) % corners.Count]);
                var b = Math.Max(corners[j], corners[(j + 1) % corners.Count]);
                if (!edgePoints.TryGetValue((a, b), out var points)) continue;
                var i1 = (from == a) ? -1 : (from == b) ? points.Count : points.IndexOfValue(from);
                var i2 = (to == a) ? -1 : (to == b) ? points.Count : points.IndexOfValue(to);
                if ((i1 == -1 && from != a) || (i2 == -1 && to != a)) continue; //not both on this edge
                for (int k = i1 + 1; k < i2; k++) face.Add(points.Values[k]);
                for (int k = i1 - 1; k > i2; k--) face.Add(points.Values[k]);
                return;
            }
        }
    }

    /// <summary>Adds the vertices of a tile to the ones of all tiles, so tiles can share them.</summary>
    private void AddTile(Tile tile)
    {
        var offset = vertices.Count;
        foreach (var pos in tile.Positions)
        {
            var v = pos + tile.Min;
            if (pos.X <= 0.001f) v.X = tile.Min.X; //exactly on the border
            if (pos.Y <= 0.001f) v.Y = tile.Min.Y;
            if (pos.X >= grid.CellSize - 0.001f) v.X = tile.Min.X + grid.CellSize;
            if (pos.Y >= grid.CellSize - 0.001f) v.Y = tile.Min.Y + grid.CellSize;
            vertices.Add(v);
        }
        tile.Positions.Clear();
        foreach (var face in tile.Faces)
        {
            for (int i = 0; i < face.Vertices.Count; i++) face.Vertices[i] += offset;
        }
    }


    /// <summary>
    /// Gives the tiles the same vertices on the borders between them, and adds the vertices of the existing nav meshes around them.
    /// </summary>
    private List<Border> JoinTiles(List<Tile> tiles, Dictionary<(int, int), Tile> tilesByPos, Func<SpaceNavGridCell, YnvFile?> getExisting)
    {
        var borders = new List<Border>();
        var remap = new Dictionary<int, int>();
        int Find(int v)
        {
            while (remap.TryGetValue(v, out var next)) v = next;
            return v;
        }

        var joins = new List<(Tile, Tile, int)>();
        foreach (var tile in tiles)
        {
            for (int side = 0; side < 4; side++)
            {
                var (dx, dy) = Sides[side];
                var x = tile.Cell.X + dx;
                var y = tile.Cell.Y + dy;
                if (tilesByPos.TryGetValue((x, y), out var other))
                {
                    if (side < 2) joins.Add((tile, other, side));
                }
                else if (x >= 0 && y >= 0 && x < grid.CellCountX && y < grid.CellCountY)
                {
                    var ynv = getExisting(grid.Cells[x, y]);
                    if (ynv?.Polys != null) borders.Add(new Border(tile, side, ynv, GetBorderPosition(tile, side)));
                }
            }
        }

        foreach (var (tile, other, side) in joins)
        {
            var line = GetBorderPosition(tile, side);
            var taken = new HashSet<int>();
            var targets = GetBorderVertices(tile, side, line).Select(Find).Distinct().ToList();
            foreach (var v in GetBorderVertices(other, side, line))
            {
                var from = Find(v);
                if (targets.Contains(from)) { taken.Add(from); continue; } //the corners can be joined already
                var to = FindNearest(targets, vertices[from], side, taken);
                if (to < 0) continue;
                taken.Add(to);
                remap[from] = to;
            }
        }
        foreach (var tile in tiles)
        {
            foreach (var face in tile.Faces)
            {
                for (int i = 0; i < face.Vertices.Count; i++) face.Vertices[i] = Find(face.Vertices[i]);
                RemoveDuplicates(face.Vertices);
            }
        }
        foreach (var (tile, other, side) in joins)
        {
            var line = GetBorderPosition(tile, side);
            var points1 = GetBorderVertices(tile, side, line);
            var points2 = GetBorderVertices(other, side, line);
            InsertPoints(tile, side, line, points2);
            InsertPoints(other, side, line, points1);
        }

        foreach (var border in borders)
        {
            var own = GetBorderVertices(border.Tile, border.Side, border.Line);
            var taken = new HashSet<int>();
            var added = new List<int>();
            foreach (var pos in border.GetPoints())
            {
                var to = FindNearest(own, pos, border.Side, taken);
                if (to >= 0)
                {
                    var corner = IsOnCorner(vertices[to]);
                    taken.Add(to);
                    if (!corner) vertices[to] = pos;
                }
                else
                {
                    added.Add(vertices.Count);
                    vertices.Add(pos);
                }
            }
            InsertPoints(border.Tile, border.Side, border.Line, added);
        }
        foreach (var tile in tiles)
        {
            tile.Faces.RemoveAll(face => face.Vertices.Count < 3);
        }
        return borders;
    }

    /// <summary>
    /// Joins faces that touch without having the same vertices. Recast simplifies both sides of a border between two kinds of
    /// ground on its own, so a side can have corners that the other one doesn't have. Peds couldn't cross those borders.
    /// </summary>
    private void JoinSeams(List<Tile> tiles)
    {
        var faces = tiles.SelectMany(tile => tile.Faces).ToList();
        RemoveOverlaps(tiles, faces);
        var faceTiles = tiles.SelectMany(tile => tile.Faces.Select(face => (face, tile))).ToDictionary(item => item.face, item => item.tile);
        var maxDistance = cellSize * 1.5f; //what the outlines can be off, real walls are further away because of the radius
        for (int pass = 0; pass < 8; pass++)
        {
            var edges = new Dictionary<(int, int), Face>();
            foreach (var face in faces) AddFaceEdges(edges, face);
            var open = edges.Where(edge => !edges.ContainsKey((edge.Key.Item2, edge.Key.Item1))).Select(edge => edge.Key).ToList();
            var directions = new Dictionary<int, List<Vector2>>(); //of the open edges at a vertex
            var lookup = new Dictionary<(int, int), List<int>>();
            foreach (var (a, b) in open)
            {
                var direction = Vector2.Normalize(vertices[b].AsVector2() - vertices[a].AsVector2());
                foreach (var v in (ReadOnlySpan<int>)[a, b])
                {
                    if (!directions.TryGetValue(v, out var list))
                    {
                        directions[v] = list = new List<Vector2>();
                        var key = ((int)MathF.Floor(vertices[v].X), (int)MathF.Floor(vertices[v].Y));
                        if (!lookup.TryGetValue(key, out var near)) lookup[key] = near = new List<int>();
                        near.Add(v);
                    }
                    list.Add(direction);
                }
            }

            var welds = new Dictionary<int, int>();
            var moved = new HashSet<int>();
            var changed = false;
            foreach (var (a, b) in open)
            {
                var start = vertices[a].AsVector2();
                var edge = vertices[b].AsVector2() - start;
                var length = edge.Length();
                if (length < 0.01f) continue;
                var direction = edge / length;
                var found = new List<(float Along, int Vertex)>();
                var min = Vector2.Min(start, start + edge) - new Vector2(maxDistance);
                var max = Vector2.Max(start, start + edge) + new Vector2(maxDistance);
                for (int y = (int)MathF.Floor(min.Y); y <= (int)MathF.Floor(max.Y); y++)
                {
                    for (int x = (int)MathF.Floor(min.X); x <= (int)MathF.Floor(max.X); x++)
                    {
                        if (!lookup.TryGetValue((x, y), out var near)) continue;
                        foreach (var v in near)
                        {
                            if (v == a || v == b || welds.ContainsKey(v)) continue;
                            if (!directions[v].Any(other => Vector2.Dot(other, direction) < -0.7f)) continue; //not the other side
                            var offset = vertices[v].AsVector2() - start;
                            var along = Vector2.Dot(offset, direction);
                            var distance = Math.Abs(offset.X * direction.Y - offset.Y * direction.X);
                            if (distance > maxDistance || along < -0.02f || along > length + 0.02f) continue;
                            if (Math.Abs(vertices[a].Z + (vertices[b].Z - vertices[a].Z) * along / length - vertices[v].Z) > options.MaxStep) continue;
                            if (along < 0.02f || along > length - 0.02f)
                            {
                                var end = (along < 0.02f) ? a : b;
                                if (Vector3.Distance(vertices[v], vertices[end]) < 0.05f && !welds.ContainsKey(end) && !welds.ContainsValue(v)) welds[v] = end;
                                continue;
                            }
                            found.Add((along, v));
                        }
                    }
                }
                if (found.Count == 0) continue;

                var face = edges[(a, b)];
                var index = face.Vertices.IndexOf(a);
                if (face.Removed || index < 0 || face.Vertices[(index + 1) % face.Vertices.Count] != b) continue; //changed already
                found.Sort();
                var last = 0.0f;
                foreach (var (along, v) in found)
                {
                    if (along - last < 0.01f || face.Vertices.Contains(v)) continue;
                    var pos = start + direction * along;
                    if (Vector2.Distance(vertices[v].AsVector2(), pos) > 0.001f)
                    {
                        if (moved.Contains(v) || IsOnAreaBorder(vertices[v]) || !CanMove(v, pos))
                        {
                            if (!Split(face, index, v)) continue;
                            changed = true;
                            break;
                        }
                        vertices[v] = new Vector3(pos, vertices[v].Z);
                    }
                    moved.Add(v);
                    moved.Add(a);
                    moved.Add(b);
                    face.Vertices.Insert(++index, v);
                    AddVertexFace(v, face);
                    last = along;
                    changed = true;
                }
            }

            if (welds.Count > 0)
            {
                changed = true;
                foreach (var face in faces)
                {
                    for (int i = 0; i < face.Vertices.Count; i++)
                    {
                        if (welds.TryGetValue(face.Vertices[i], out var to)) face.Vertices[i] = to;
                    }
                    RemoveDuplicates(face.Vertices);
                }
                foreach (var tile in tiles) tile.Faces.RemoveAll(face => face.Vertices.Count < 3);
                faces.RemoveAll(face => face.Vertices.Count < 3);
                vertexFaces = null;
            }
            if (!changed) break;
        }
        vertexFaces = null;
        foreach (var tile in tiles) tile.Faces.RemoveAll(face => face.Removed);

        //adds a vertex after another one of the face, and cuts it in two from there, as it can be dented
        bool Split(Face face, int index, int v)
        {
            var count = face.Vertices.Count;
            for (int cut = 2; cut < count; cut++)
            {
                var first = new Face { Area = face.Area };
                var second = new Face { Area = face.Area };
                first.Vertices.Add(v);
                second.Vertices.Add(v);
                for (int i = 1; i <= cut; i++) first.Vertices.Add(face.Vertices[(index + i) % count]);
                for (int i = cut; i <= count; i++) second.Vertices.Add(face.Vertices[(index + i) % count]);
                if (GetArea2D(first.Vertices) <= 0.0001f || GetArea2D(second.Vertices) <= 0.0001f || !IsConvex(first.Vertices) || !IsConvex(second.Vertices)) continue;
                face.Removed = true;
                foreach (var part in (ReadOnlySpan<Face>)[first, second])
                {
                    faces.Add(part);
                    faceTiles[face].Faces.Add(part);
                    faceTiles[part] = faceTiles[face];
                }
                faces.Remove(face);
                faceTiles[face].Faces.Remove(face);
                vertexFaces = null;
                return true;
            }
            return false;
        }

        //the faces around it can't get turned over or dented
        bool CanMove(int v, Vector2 pos)
        {
            var old = vertices[v];
            vertices[v] = new Vector3(pos, old.Z);
            var ok = GetVertexFaces(v).All(face => GetArea2D(face.Vertices) > 0 && IsConvex(face.Vertices));
            vertices[v] = old;
            return ok;
        }

        List<Face> GetVertexFaces(int v)
        {
            if (vertexFaces == null)
            {
                vertexFaces = new Dictionary<int, List<Face>>();
                foreach (var face in faces)
                {
                    foreach (var vertex in face.Vertices) AddVertexFace(vertex, face);
                }
            }
            return vertexFaces[v];
        }
    }
    private Dictionary<int, List<Face>>? vertexFaces;

    /// <summary>Recast can make triangles that are on top of each other, and only one of those can be linked to the next one.</summary>
    private void RemoveOverlaps(List<Tile> tiles, List<Face> faces)
    {
        var edges = new Dictionary<(int, int), Face>();
        var removed = false;
        foreach (var face in faces.OrderByDescending(face => GetArea2D(face.Vertices)))
        {
            for (int i = 0; i < face.Vertices.Count && !face.Removed; i++)
            {
                if (!edges.ContainsKey((face.Vertices[i], face.Vertices[(i + 1) % face.Vertices.Count]))) continue;
                face.Removed = removed = true; //both are on the same side of this edge
            }
            if (!face.Removed) AddFaceEdges(edges, face);
        }
        if (!removed) return;
        foreach (var tile in tiles) tile.Faces.RemoveAll(face => face.Removed);
        faces.RemoveAll(face => face.Removed);
    }

    private void AddVertexFace(int v, Face face)
    {
        if (vertexFaces == null) return;
        if (!vertexFaces.TryGetValue(v, out var list)) vertexFaces[v] = list = new List<Face>();
        list.Add(face);
    }

    private bool IsOnAreaBorder(Vector3 v) => IsBorder(v.X) || IsBorder(v.Y);

    private static readonly (int, int)[] Sides = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    private static float Along(Vector3 v, int side) => ((side & 1) == 0) ? v.Y : v.X;
    private static float Across(Vector3 v, int side) => ((side & 1) == 0) ? v.X : v.Y;

    private float GetBorderPosition(Tile tile, int side)
    {
        return Across(tile.Min, side) + ((side < 2) ? grid.CellSize : 0);
    }

    private bool IsOnCorner(Vector3 v)
    {
        var rel = grid.GetCellRel(v);
        return rel.X == MathF.Round(rel.X) && rel.Y == MathF.Round(rel.Y);
    }

    private List<int> GetBorderVertices(Tile tile, int side, float line)
    {
        return tile.Faces.SelectMany(face => face.Vertices).Where(v => Across(vertices[v], side) == line).Distinct().OrderBy(v => Along(vertices[v], side)).ToList();
    }

    private int FindNearest(List<int> targets, Vector3 pos, int side, HashSet<int> taken)
    {
        var nearest = -1;
        var nearestDistance = WeldDistance;
        foreach (var target in targets)
        {
            var distance = Math.Abs(Along(vertices[target], side) - Along(pos, side));
            if (distance > nearestDistance || taken.Contains(target) || Math.Abs(vertices[target].Z - pos.Z) > options.MaxStep) continue;
            nearest = target;
            nearestDistance = distance;
        }
        return nearest;
    }

    /// <summary>Adds points to the edges on the border that they are on.</summary>
    private void InsertPoints(Tile tile, int side, float line, List<int> points)
    {
        if (points.Count == 0) return;
        var found = new List<(float, int)>();
        foreach (var face in tile.Faces)
        {
            for (int i = 0; i < face.Vertices.Count; i++)
            {
                var a = vertices[face.Vertices[i]];
                var b = vertices[face.Vertices[(i + 1) % face.Vertices.Count]];
                if (Across(a, side) != line || Across(b, side) != line) continue;
                var start = Along(a, side);
                var length = Along(b, side) - start;
                if (length == 0) continue;
                found.Clear();
                foreach (var point in points)
                {
                    if (face.Vertices.Contains(point)) continue;
                    var t = (Along(vertices[point], side) - start) / length;
                    if (t * Math.Abs(length) < 0.01f || (1 - t) * Math.Abs(length) < 0.01f) continue;
                    if (Math.Abs(vertices[point].Z - (a.Z + (b.Z - a.Z) * t)) > options.MaxStep) continue;
                    if (found.Any(f => Math.Abs(f.Item1 - t) * Math.Abs(length) < 0.01f)) continue;
                    found.Add((t, point));
                }
                found.Sort();
                face.Vertices.InsertRange(i + 1, found.Select(f => f.Item2));
                i += found.Count;
            }
        }
    }

    private static void RemoveDuplicates(List<int> face)
    {
        for (int i = face.Count - 1; i >= 0 && face.Count > 1; i--)
        {
            if (face[i] == face[(i + 1) % face.Count]) face.RemoveAt(i);
        }
    }


    /// <summary>Merges neighbouring faces as long as they stay convex and flat, starting with the smallest ones.</summary>
    private void MergeFaces(Tile tile)
    {
        var edges = new Dictionary<(int, int), Face>();
        var queue = new PriorityQueue<Face, float>();
        foreach (var face in tile.Faces)
        {
            AddFaceEdges(edges, face);
            queue.Enqueue(face, GetArea2D(face.Vertices));
        }

        while (queue.TryDequeue(out var face, out _))
        {
            if (face.Removed) continue;
            Face? best = null;
            Face? bestOther = null;
            var bestScore = 0.0f;
            for (int i = 0; i < face.Vertices.Count; i++)
            {
                var a = face.Vertices[i];
                var b = face.Vertices[(i + 1) % face.Vertices.Count];
                if (!edges.TryGetValue((b, a), out var other) || other == face || other == bestOther || other.Area != face.Area) continue;
                var merged = TryMerge(face, other, edges);
                if (merged == null) continue;
                var score = GetCompactness(merged.Vertices);
                if (score <= bestScore) continue;
                best = merged;
                bestOther = other;
                bestScore = score;
            }
            if (best == null) continue;
            RemoveFaceEdges(edges, face);
            RemoveFaceEdges(edges, bestOther!);
            face.Removed = true;
            bestOther!.Removed = true;
            AddFaceEdges(edges, best);
            tile.Faces.Add(best);
            queue.Enqueue(best, GetArea2D(best.Vertices));
        }
        tile.Faces.RemoveAll(face => face.Removed);
    }

    private static void AddFaceEdges(Dictionary<(int, int), Face> edges, Face face)
    {
        for (int i = 0; i < face.Vertices.Count; i++)
        {
            edges.TryAdd((face.Vertices[i], face.Vertices[(i + 1) % face.Vertices.Count]), face);
        }
    }
    private static void RemoveFaceEdges(Dictionary<(int, int), Face> edges, Face face)
    {
        for (int i = 0; i < face.Vertices.Count; i++)
        {
            var key = (face.Vertices[i], face.Vertices[(i + 1) % face.Vertices.Count]);
            if (edges.TryGetValue(key, out var current) && current == face) edges.Remove(key);
        }
    }

    private Face? TryMerge(Face face, Face other, Dictionary<(int, int), Face> edges)
    {
        var v1 = face.Vertices;
        var v2 = other.Vertices;
        bool IsShared(int i) => edges.TryGetValue((v1[(i + 1) % v1.Count], v1[i % v1.Count]), out var neighbour) && neighbour == other;

        var shared = 0;
        var start = -1;
        for (int i = 0; i < v1.Count; i++)
        {
            if (!IsShared(i)) continue;
            shared++;
            if (!IsShared(i + v1.Count - 1)) start = i;
        }
        if (start < 0 || shared >= v2.Count || v1.Count + v2.Count - shared * 2 > MaxPolygonVertices) return null;
        for (int i = 0; i < shared; i++)
        {
            if (!IsShared(start + i)) return null; //they touch in more than one place
        }

        var merged = new Face { Area = face.Area };
        for (int i = start + shared; i <= start + v1.Count; i++) merged.Vertices.Add(v1[i % v1.Count]);
        var own = merged.Vertices.Count;
        var index = v2.IndexOf(v1[start]);
        for (int i = 1; i < v2.Count - shared; i++)
        {
            var v = v2[(index + i) % v2.Count];
            if (merged.Vertices.IndexOf(v, 0, own) >= 0) return null;
            merged.Vertices.Add(v);
        }

        if (!IsConvex(merged.Vertices)) return null;

        merged.InnerPoints.AddRange(face.InnerPoints);
        merged.InnerPoints.AddRange(other.InnerPoints);
        for (int i = 1; i < shared; i++) merged.InnerPoints.Add(vertices[v1[(start + i) % v1.Count]]);

        GetPlane(merged.Vertices, out var center, out var normal);
        if (normal.Z <= 0) return null;
        foreach (var v in merged.Vertices)
        {
            if (Math.Abs(Vector3.Dot(vertices[v] - center, normal)) > options.HeightError) return null;
        }
        foreach (var point in merged.InnerPoints)
        {
            if (Math.Abs(Vector3.Dot(point - center, normal)) > options.HeightError) return null;
        }
        return merged;
    }

    private bool IsConvex(List<int> face)
    {
        for (int i = 0; i < face.Count; i++)
        {
            var a = vertices[face[i]];
            var b = vertices[face[(i + 1) % face.Count]];
            var c = vertices[face[(i + 2) % face.Count]];
            var length = Vector2.Distance(a.AsVector2(), c.AsVector2());
            if (Cross2D(a, b, c) < -ConvexError * Math.Max(length, 0.01f)) return false;
            if (Vector2.Dot(b.AsVector2() - a.AsVector2(), c.AsVector2() - b.AsVector2()) < 0 && Cross2D(a, b, c) <= ConvexError * length) return false; //folds back
        }
        return true;
    }

    private void GetPlane(List<int> face, out Vector3 center, out Vector3 normal)
    {
        center = Vector3.Zero;
        foreach (var v in face) center += vertices[v] / face.Count;
        normal = Vector3.Zero;
        for (int i = 0; i < face.Count; i++)
        {
            normal += Vector3.Cross(vertices[face[i]] - center, vertices[face[(i + 1) % face.Count]] - center);
        }
        normal = Vector3.SafeNormalize(normal);
    }

    /// <summary>Twice the area of a triangle, seen from above. Positive when it's counter clockwise.</summary>
    private static float Cross2D(Vector3 a, Vector3 b, Vector3 c)
    {
        return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
    }

    private float GetArea2D(List<int> face)
    {
        var area = 0.0f;
        for (int i = 2; i < face.Count; i++) area += Cross2D(vertices[face[0]], vertices[face[i - 1]], vertices[face[i]]);
        return area * 0.5f;
    }

    private float GetCompactness(List<int> face)
    {
        var length = 0.0f;
        for (int i = 0; i < face.Count; i++) length += Vector2.Distance(vertices[face[i]].AsVector2(), vertices[face[(i + 1) % face.Count]].AsVector2());
        return GetArea2D(face) / (length * length);
    }

    /// <summary>Removes the vertices that are only on a straight edge.</summary>
    private void RemoveEdgeVertices(List<Tile> tiles)
    {
        var faces = new Dictionary<int, (Face, Face?, int)>();
        foreach (var tile in tiles)
        {
            foreach (var face in tile.Faces)
            {
                foreach (var v in face.Vertices)
                {
                    faces[v] = faces.TryGetValue(v, out var found) ? (found.Item1, face, found.Item3 + 1) : (face, null, 1);
                }
            }
        }

        foreach (var (v, (face, other, count)) in faces)
        {
            if (count > 2 || face.Vertices.Count <= 3 || other?.Vertices.Count <= 3 || IsOnCorner(vertices[v])) continue;
            var i = face.Vertices.IndexOf(v);
            var a = face.Vertices[(i + face.Vertices.Count - 1) % face.Vertices.Count];
            var b = face.Vertices[(i + 1) % face.Vertices.Count];
            var j = -1;
            if (other != null)
            {
                j = other.Vertices.IndexOf(v);
                if (other.Vertices[(j + 1) % other.Vertices.Count] != a || other.Vertices[(j + other.Vertices.Count - 1) % other.Vertices.Count] != b) continue;
            }

            var points = new List<Vector3> { vertices[v] };
            if (removedEdgePoints.TryGetValue(GetEdgeKey(a, v), out var points1)) points.AddRange(points1);
            if (removedEdgePoints.TryGetValue(GetEdgeKey(v, b), out var points2)) points.AddRange(points2);
            if (points.Any(point => GetSegmentDistance(point, vertices[a], vertices[b]) > EdgeError)) continue;

            face.Vertices.RemoveAt(i);
            other?.Vertices.RemoveAt(j);
            if (!IsConvex(face.Vertices) || (other != null && !IsConvex(other.Vertices)))
            {
                face.Vertices.Insert(i, v);
                other?.Vertices.Insert(j, v);
                continue;
            }
            removedEdgePoints[GetEdgeKey(a, b)] = points;
        }
    }

    private static (int, int) GetEdgeKey(int a, int b) => (a < b) ? (a, b) : (b, a);

    private static float GetSegmentDistance(Vector3 point, Vector3 a, Vector3 b)
    {
        var edge = b - a;
        var t = Math.Clamp(Vector3.Dot(point - a, edge) / Math.Max(edge.LengthSquared(), 1e-9f), 0.0f, 1.0f);
        return Vector3.Distance(point, a + edge * t);
    }


    /// <summary>Removes small pieces that aren't connected to anything.</summary>
    private void RemoveIslands(List<Tile> tiles, List<Border> borders)
    {
        var edges = new Dictionary<(int, int), Face>();
        foreach (var tile in tiles)
        {
            tile.Faces.RemoveAll(face => GetArea2D(face.Vertices) < 0.001f);
            foreach (var face in tile.Faces) AddFaceEdges(edges, face);
        }
        var visited = new HashSet<Face>();
        var island = new List<Face>();
        foreach (var start in tiles.SelectMany(tile => tile.Faces))
        {
            if (!visited.Add(start)) continue;
            island.Clear();
            island.Add(start);
            var area = 0.0f;
            for (int n = 0; n < island.Count; n++)
            {
                var face = island[n];
                area += GetArea2D(face.Vertices);
                for (int i = 0; i < face.Vertices.Count; i++)
                {
                    if (edges.TryGetValue((face.Vertices[(i + 1) % face.Vertices.Count], face.Vertices[i]), out var other) && visited.Add(other)) island.Add(other);
                }
            }
            if (area >= options.MinIslandArea) continue;
            if (borders.Any(border => island.Any(face => border.Tile.Faces.Contains(face) && face.Vertices.Any(v => Across(vertices[v], border.Side) == border.Line)))) continue; //can go on in the next area
            foreach (var face in island) face.Removed = true;
        }
        foreach (var tile in tiles) tile.Faces.RemoveAll(face => face.Removed);
    }

    private NavMeshResult BuildYnvs(List<Tile> tiles, List<Border> borders, Func<SpaceNavGridCell, YnvFile?> getExisting)
    {
        var result = new NavMeshResult();
        var builder = new YnvBuilder();
        var edges = new Dictionary<(int, int), Face>();
        foreach (var tile in tiles)
        {
            if (tile.Faces.Count > MaxPolygons)
            {
                throw new InvalidOperationException($"The nav mesh for area {tile.Cell.FileX}, {tile.Cell.FileY} has {tile.Faces.Count} polygons and the maximum is {MaxPolygons}. Use a larger height error.");
            }
            foreach (var face in tile.Faces)
            {
                AddFaceEdges(edges, face);
                face.Poly = CreatePoly(tile, face);
            }
        }

        foreach (var tile in tiles)
        {
            var walls = new WallLookup(tile.Min, grid.CellSize);
            foreach (var face in tile.Faces)
            {
                for (int i = 0; i < face.Vertices.Count; i++)
                {
                    var a = face.Vertices[i];
                    var b = face.Vertices[(i + 1) % face.Vertices.Count];
                    if (!edges.ContainsKey((b, a)) && !borders.Any(border => border.Tile == tile && border.IsOnLine(vertices[a], vertices[b]))) walls.Add(vertices[a], vertices[b]);
                }
            }

            foreach (var face in tile.Faces)
            {
                var poly = face.Poly!;
                poly.Edges = new YnvEdge[face.Vertices.Count];
                for (int i = 0; i < face.Vertices.Count; i++)
                {
                    var a = face.Vertices[i];
                    var b = face.Vertices[(i + 1) % face.Vertices.Count];
                    var neighbour = (edges.TryGetValue((b, a), out var other) && edges[(a, b)] == face) ? other.Poly : null; //only when it's joined back to this one
                    var middle = (vertices[a] + vertices[b]) * 0.5f;
                    neighbour ??= borders.FirstOrDefault(border => border.Tile == tile && border.IsOnLine(vertices[a], vertices[b]))?.FindPoly(middle, options.MaxStep);
                    var onBorder = (Across(vertices[a], 0) == Across(vertices[b], 0) && IsBorder(Across(vertices[a], 0))) || (Across(vertices[a], 1) == Across(vertices[b], 1) && IsBorder(Across(vertices[a], 1)));
                    var clearance = (neighbour != null) ? walls.GetDistance(middle, 31 * ClearanceStep) : 0;
                    poly.Edges[i] = CreateEdge(neighbour, onBorder, (uint)(clearance / ClearanceStep));
                }
            }

            if (tile.Faces.Count == 0) continue;
            if (options.ClimbLinks) AddClimbLinks(tile);
            var ynv = builder.AddCell(tile.Cell, tile.Faces.Select(face => face.Poly!).ToList());
            var existing = getExisting(tile.Cell);
            if (existing != null) CopyPortals(existing, ynv);
            result.Generated.Add(ynv);
        }
        builder.FinishCells();

        foreach (var group in borders.GroupBy(border => border.Ynv))
        {
            var changed = false;
            foreach (var border in group.Where(border => border.Tile.Faces.Count > 0)) changed |= border.LinkExisting(border.Tile.Faces.Select(face => face.Poly!), options.MaxStep);
            if (!changed) continue;
            group.Key.HasChanged = true;
            group.Key.BuildStructs();
            result.ChangedNeighbours.Add(group.Key);
        }
        return result;
    }

    //The types of links in the game's own files. The lowest 2 bits are in Poly1Unk2 and the highest one is in Poly1Unk3.
    private const uint LinkClimbLow = 2; //over something up to 1 m high
    private const uint LinkClimbHigh = 4; //up to 3 m
    private const uint LinkDrop = 6;

    /// <summary>
    /// Links the edges that don't lead anywhere to the ground on the other side of a fence, or below it, when a ped can get there
    /// by climbing or dropping. The limits are the ones that the game's own files stay within.
    /// </summary>
    private void AddClimbLinks(Tile tile)
    {
        const float lookupSize = 4.0f;
        const float step = 0.25f;
        const float maxDistance = 3.5f;
        const float maxDrop = 10.0f;
        (int, int) GetKey(float x, float y) => ((int)MathF.Floor(x / lookupSize), (int)MathF.Floor(y / lookupSize));

        var lookup = new Dictionary<(int, int), List<YnvPoly>>();
        foreach (var face in tile.Faces)
        {
            if (face.Area == AreaWater) continue;
            var (x1, y1) = GetKey(face.Poly!.Vertices.Min(v => v.X), face.Poly.Vertices.Min(v => v.Y));
            var (x2, y2) = GetKey(face.Poly.Vertices.Max(v => v.X), face.Poly.Vertices.Max(v => v.Y));
            for (int y = y1; y <= y2; y++)
            {
                for (int x = x1; x <= x2; x++)
                {
                    if (!lookup.TryGetValue((x, y), out var list)) lookup[(x, y)] = list = new List<YnvPoly>();
                    list.Add(face.Poly);
                }
            }
        }

        var rays = new RayLookup(tile.Ground.Collision);
        Parallel.ForEach(tile.Faces, face =>
        {
            if (face.Area == AreaWater) return;
            var poly = face.Poly!;
            for (int i = 0; i < poly.Edges.Length; i++)
            {
                if (poly.Edges[i].Poly1 != null) continue;
                var a = poly.Vertices[i];
                var b = poly.Vertices[(i + 1) % poly.Vertices.Length];
                if (Vector2.Distance(a.AsVector2(), b.AsVector2()) < 0.3f) continue;
                var start = (a + b) * 0.5f;
                var outside = Vector2.Normalize(new Vector2(b.Y - a.Y, a.X - b.X));
                if (FindLink(poly, start, outside) is not { } link) continue;
                poly.Edges[i] = CreateEdge(link.Poly, false, 0);
                poly.Edges[i].Poly1Unk2 = link.Type & 3;
                poly.Edges[i].Poly1Unk3 = link.Type >> 2;
                poly.Edges[i].Poly2Unk3 = ((link.Type == LinkClimbHigh) ? 1u : 0u) | ((link.Height < -3.5f) ? 2u : 0u);
            }
        });

        (YnvPoly Poly, uint Type, float Height)? FindLink(YnvPoly own, Vector3 start, Vector2 outside)
        {
            for (float distance = step; distance <= maxDistance; distance += step)
            {
                var pos = start + new Vector3(outside * distance, 0);
                if (!lookup.TryGetValue(GetKey(pos.X, pos.Y), out var polys)) continue;
                foreach (var (poly, z) in polys.Select(poly => (poly, GetHeight(poly, pos))).Where(found => found.Item2 <= start.Z + 3.0f && found.Item2 >= start.Z - maxDrop).OrderByDescending(found => found.Item2))
                {
                    if (poly == own || own.Edges.Any(edge => edge.Poly1 == poly)) return null; //just around the corner
                    var end = new Vector3(pos.X, pos.Y, z);
                    var height = z - start.Z;
                    if (height < -0.4f && IsClear(start, end, 0.5f, 1.6f)) return (poly, LinkDrop, height);
                    if (height <= 1.0f && IsClear(start, end, 1.2f, 1.8f)) return (poly, LinkClimbLow, height);
                    if (IsClear(start, end, 3.2f, 3.8f)) return (poly, LinkClimbHigh, height);
                }
            }
            return null;
        }

        //up to the first height, across at both heights, and down to the ground there
        bool IsClear(Vector3 start, Vector3 end, float low, float high)
        {
            var above = new Vector3(start.X, start.Y, start.Z + high);
            var to = new Vector3(end.X, end.Y, start.Z + high);
            if (rays.IsBlocked(above, to)) return false;
            above.Z = to.Z = start.Z + low;
            if (rays.IsBlocked(above, to)) return false;
            return !rays.IsBlocked(start + new Vector3(0, 0, 0.4f), above with { Z = start.Z + high }) && !rays.IsBlocked(to with { Z = start.Z + high }, end + new Vector3(0, 0, 0.2f));
        }

        static float GetHeight(YnvPoly poly, Vector3 pos)
        {
            var verts = poly.Vertices;
            for (int i = 2; i < verts.Length; i++)
            {
                var area = Cross2D(verts[0], verts[i - 1], verts[i]);
                if (area < 1e-6f) continue;
                var u = Cross2D(verts[i - 1], verts[i], pos) / area;
                var v = Cross2D(verts[i], verts[0], pos) / area;
                if (u >= 0 && v >= 0 && u + v <= 1) return u * verts[0].Z + v * verts[i - 1].Z + (1 - u - v) * verts[i].Z;
            }
            return float.NaN;
        }
    }

    private bool IsBorder(float value)
    {
        var rel = (value - grid.CornerX) / grid.CellSize; //the corner is the same for x and y
        return rel == MathF.Round(rel);
    }

    internal static YnvEdge CreateEdge(YnvPoly? neighbour, bool onBorder, uint clearance)
    {
        var edge = new YnvEdge
        {
            Poly1 = neighbour!,
            Poly2 = neighbour!,
            AreaID1 = 0x3FFF,
            AreaID2 = 0x3FFF,
            PolyID1 = 0x3FFF,
            PolyID2 = 0x3FFF,
        };
        if (neighbour != null)
        {
            edge.Poly1Unk3 = Math.Min(clearance, 31u) << 1; //free space around the edge
            edge.Poly2Unk3 = onBorder ? 4u : 0u;
        }
        else
        {
            edge.Poly1Unk2 = 1;
            edge.Poly2Unk2 = 1;
            edge.Poly2Unk3 = onBorder ? 5u : 1u;
        }
        return edge;
    }

    private YnvPoly CreatePoly(Tile tile, Face face)
    {
        GetPlane(face.Vertices, out var center, out var normal);
        var area = GetArea2D(face.Vertices);
        var poly = new YnvPoly
        {
            Vertices = face.Vertices.Select(v => vertices[v]).ToArray(),
            B00_AvoidUnk = area < 2.0f, //small
            B01_AvoidUnk = area > 40.0f, //large
            B02_IsFootpath = face.Area == AreaFootpath,
            B03_IsUnderground = tile.Ground.IsCovered(center, options.AgentHeight),
            B06_SteepSlope = face.Area == AreaSteep,
            B07_IsWater = face.Area == AreaWater || face.Area == AreaShallowWater,
            B21_IsShallowWater = face.Area == AreaShallowWater,
            B22_FootpathUnk1 = face.Area == AreaFootpath,
        };
        poly.B14_IsInterior = tile.Ground.IsInterior(center);
        poly.B18_IsRoad = face.Area == AreaGround && !poly.B14_IsInterior && (IsRoad?.Invoke(center) ?? false);

        var min = poly.Vertices.Aggregate(Vector3.Min);
        var max = poly.Vertices.Aggregate(Vector3.Max);
        var relative = (center - min) / Vector3.Max(max - min, new Vector3(0.001f));
        poly.UnkX = (byte)Math.Clamp(relative.X * 255.0f, 0, 255);
        poly.UnkY = (byte)Math.Clamp(relative.Y * 255.0f, 0, 255);
        return poly;
    }

    /// <summary>Keeps the links (ladders and drops) and points of the old nav mesh that are still on the ground.</summary>
    private void CopyPortals(YnvFile from, YnvFile to)
    {
        var portals = new List<YnvPortal>();
        var links = new Dictionary<YnvPoly, List<ushort>>();
        foreach (var portal in from.Portals ?? [])
        {
            var start = FindPoly(to.Polys, portal.PositionFrom, 1.0f) ?? FindPoly(to.Polys, portal.PositionFrom, 1.0f, 0.7f); //they can be close to a wall
            var end = FindPoly(to.Polys, portal.PositionTo, 1.0f) ?? FindPoly(to.Polys, portal.PositionTo, 1.0f, 0.7f);
            if (start == null || end == null || start == end || portal.AreaIDFrom != portal.AreaIDTo) continue;
            if (GetLinks(start).Count >= 7 || GetLinks(end).Count >= 7) continue; //3 bits
            var index = (ushort)portals.Count;
            var copy = new YnvPortal { Ynv = to, RawData = portal.RawData, Index = index, PositionFrom = portal.PositionFrom, PositionTo = portal.PositionTo };
            copy.PolyIDFrom1 = copy.PolyIDFrom2 = (ushort)start.Index;
            copy.PolyIDTo1 = copy.PolyIDTo2 = (ushort)end.Index;
            GetLinks(start).Add(index);
            GetLinks(end).Add(index);
            portals.Add(copy);
        }
        foreach (var (poly, list) in links)
        {
            if (list.Count > 0) poly.PortalLinks = list.ToArray();
        }
        if (portals.Count > 0) to.Portals = portals;

        var points = new List<YnvPoint>();
        foreach (var point in from.Points ?? [])
        {
            if (FindPoly(to.Polys, point.Position, 1.0f) == null) continue;
            points.Add(new YnvPoint { Ynv = to, RawData = point.RawData, Position = point.Position });
        }
        if (points.Count > 0) to.Points = points;

        List<ushort> GetLinks(YnvPoly poly)
        {
            if (!links.TryGetValue(poly, out var list)) links[poly] = list = new List<ushort>();
            return list;
        }
    }

    /// <summary>The polygon under or just above a position.</summary>
    public static YnvPoly? FindPoly(IEnumerable<YnvPoly> polys, Vector3 pos, float maxHeight, float maxOutside = 0.05f)
    {
        YnvPoly? nearest = null;
        foreach (var poly in polys)
        {
            var verts = poly.Vertices;
            var inside = verts != null && verts.Length >= 3;
            for (int i = 0; inside && i < verts!.Length; i++)
            {
                var a = verts[i];
                var b = verts[(i + 1) % verts.Length];
                inside = Cross2D(a, b, pos) >= -maxOutside * Vector2.Distance(a.AsVector2(), b.AsVector2());
            }
            if (!inside) continue;
            var center = Vector3.Zero;
            foreach (var v in verts!) center += v / verts.Length;
            var normal = Vector3.Zero;
            for (int i = 0; i < verts.Length; i++) normal += Vector3.Cross(verts[i] - center, verts[(i + 1) % verts.Length] - center);
            if (normal.Z <= 0) continue;
            var height = center.Z - ((pos.X - center.X) * normal.X + (pos.Y - center.Y) * normal.Y) / normal.Z;
            if (Math.Abs(height - pos.Z) > maxHeight) continue;
            maxHeight = Math.Abs(height - pos.Z);
            nearest = poly;
        }
        return nearest;
    }


    private sealed class Face
    {
        public List<int> Vertices { get; } = new List<int>();
        /// <summary>Vertices that disappeared by merging, to check that the face stays close to the ground.</summary>
        public List<Vector3> InnerPoints { get; } = new List<Vector3>();
        public int Area;
        public bool Removed;
        public YnvPoly? Poly;
    }

    private sealed class Tile
    {
        public required SpaceNavGridCell Cell;
        public Vector3 Min;
        public GroundLookup Ground = null!;
        public List<Vector3> Positions { get; } = new List<Vector3>();
        public List<Face> Faces { get; } = new List<Face>();
    }

    /// <summary>A side of a tile that has an existing nav mesh next to it.</summary>
    private sealed class Border
    {
        public Tile Tile { get; }
        public int Side { get; }
        public YnvFile Ynv { get; }
        public float Line { get; }
        private readonly List<(YnvPoly Poly, int Index, Vector3 A, Vector3 B)> edges = new List<(YnvPoly, int, Vector3, Vector3)>();

        public Border(Tile tile, int side, YnvFile ynv, float line)
        {
            Tile = tile;
            Side = side;
            Ynv = ynv;
            Line = line;
            foreach (var poly in ynv.Polys)
            {
                for (int i = 0; i < (poly.Vertices?.Length ?? 0); i++)
                {
                    var a = poly.Vertices![i];
                    var b = poly.Vertices[(i + 1) % poly.Vertices.Length];
                    if (Math.Abs(Across(a, side) - line) < 0.02f && Math.Abs(Across(b, side) - line) < 0.02f) edges.Add((poly, i, a, b));
                }
            }
        }

        public bool IsOnLine(Vector3 a, Vector3 b) => Across(a, Side) == Line && Across(b, Side) == Line;

        /// <summary>The vertices of the existing nav mesh on this border.</summary>
        public List<Vector3> GetPoints()
        {
            return edges.SelectMany(edge => new[] { edge.A, edge.B }).Distinct().Select(v => ((Side & 1) == 0) ? new Vector3(Line, v.Y, v.Z) : new Vector3(v.X, Line, v.Z)).ToList();
        }

        public YnvPoly? FindPoly(Vector3 pos, float maxHeight)
        {
            var index = FindEdge(edges.Select(edge => (edge.A, edge.B)), pos, maxHeight);
            return (index >= 0) ? edges[index].Poly : null;
        }

        private int FindEdge(IEnumerable<(Vector3, Vector3)> candidates, Vector3 pos, float maxHeight)
        {
            var found = -1;
            var index = 0;
            foreach (var (a, b) in candidates)
            {
                var length = Along(b, Side) - Along(a, Side);
                var t = (length != 0) ? (Along(pos, Side) - Along(a, Side)) / length : -1;
                if (t >= 0 && t <= 1)
                {
                    var height = Math.Abs(a.Z + (b.Z - a.Z) * t - pos.Z);
                    if (height <= maxHeight)
                    {
                        maxHeight = height;
                        found = index;
                    }
                }
                index++;
            }
            return found;
        }

        /// <summary>Changes the edges of the existing nav mesh on this border to the new polygons.</summary>
        public bool LinkExisting(IEnumerable<YnvPoly> polys, float maxHeight)
        {
            var areaID = (uint)(Tile.Cell.X + Tile.Cell.Y * 100);
            var candidates = new List<(YnvPoly Poly, Vector3 A, Vector3 B)>();
            foreach (var poly in polys)
            {
                for (int i = 0; i < poly.Vertices.Length; i++)
                {
                    var a = poly.Vertices[i];
                    var b = poly.Vertices[(i + 1) % poly.Vertices.Length];
                    if (IsOnLine(a, b)) candidates.Add((poly, a, b));
                }
            }

            var changed = false;
            var handled = new HashSet<YnvEdge>();
            foreach (var (poly, index, a, b) in edges)
            {
                var old = poly.Edges?[index];
                if (old == null) continue;
                handled.Add(old);
                var found = FindEdge(candidates.Select(candidate => (candidate.A, candidate.B)), (a + b) * 0.5f, maxHeight);
                if (found < 0 && old.PolyID1 == 0x3FFF) continue; //wasn't joined and still isn't
                var edge = CreateEdge((found >= 0) ? candidates[found].Poly : null, true, 0);
                if (found >= 0) edge.Poly1Unk3 = (old.PolyID1 != 0x3FFF) ? old.Poly1Unk3 : 2u;
                edge.Ynv = Ynv;
                poly.Edges![index] = edge;
                handled.Add(edge);
                poly.B19_IsCellEdge = poly.Edges.Any(e => e.PolyID1 != 0x3FFF && e.AreaID1 != Ynv.AreaID || (e.Poly1 != null && e.Poly1.Ynv != Ynv));
                changed = true;
            }

            foreach (var poly in Ynv.Polys) //the old polygons don't exist anymore, also for edges that aren't exactly on the border
            {
                for (int i = 0; i < (poly.Edges?.Length ?? 0); i++)
                {
                    var edge = poly.Edges![i];
                    if (edge == null || edge.PolyID1 == 0x3FFF || edge.AreaID1 != areaID || handled.Contains(edge)) continue;
                    poly.Edges[i] = CreateEdge(null, true, 0);
                    poly.Edges[i].Ynv = Ynv;
                    changed = true;
                }
            }
            return changed;
        }
    }

    /// <summary>Finds the collision under a position.</summary>
    private sealed class GroundLookup
    {
        private const float BinSize = 2.0f;
        public NavMeshCollision Collision { get; }
        private readonly Vector3[] normals;
        private readonly List<int>?[] bins;
        private readonly Vector3 min;
        private readonly int size;
        private readonly float minNormalZ;

        public GroundLookup(NavMeshCollision collision, Vector3 min, Vector3 max, float maxSlope)
        {
            Collision = collision;
            this.min = min;
            minNormalZ = MathF.Cos(maxSlope * MathF.PI / 180.0f);
            size = (int)Math.Ceiling(Math.Max(max.X - min.X, max.Y - min.Y) / BinSize) + 1;
            bins = new List<int>?[size * size];
            normals = new Vector3[collision.TriangleCount];
            for (int i = 0; i < normals.Length; i++)
            {
                var a = collision.Vertices[i * 3];
                var b = collision.Vertices[i * 3 + 1];
                var c = collision.Vertices[i * 3 + 2];
                normals[i] = Vector3.SafeNormalize(Vector3.Cross(b - a, c - a));
                if (Math.Abs(normals[i].Z) < 0.01f) continue; //never under anything
                var (x1, y1) = GetBin(Vector3.Min(a, Vector3.Min(b, c)));
                var (x2, y2) = GetBin(Vector3.Max(a, Vector3.Max(b, c)));
                for (int y = y1; y <= y2; y++)
                {
                    for (int x = x1; x <= x2; x++)
                    {
                        (bins[y * size + x] ??= new List<int>()).Add(i);
                    }
                }
            }
        }

        public Vector3 GetNormal(int triangle) => normals[triangle];

        private (int, int) GetBin(Vector3 pos)
        {
            return (Math.Clamp((int)((pos.X - min.X) / BinSize), 0, size - 1), Math.Clamp((int)((pos.Y - min.Y) / BinSize), 0, size - 1));
        }

        /// <summary>The triangles above and below a position, with their height there.</summary>
        private IEnumerable<(int Triangle, float Height)> GetSurfaces(Vector3 pos)
        {
            var (x, y) = GetBin(pos);
            var bin = bins[y * size + x];
            if (bin == null) yield break;
            foreach (var i in bin)
            {
                var a = Collision.Vertices[i * 3];
                var b = Collision.Vertices[i * 3 + 1];
                var c = Collision.Vertices[i * 3 + 2];
                var area = Cross2D(a, b, c);
                var u = Cross2D(b, c, pos) / area;
                var v = Cross2D(c, a, pos) / area;
                if (u < -0.0001f || v < -0.0001f || u + v > 1.0001f) continue;
                yield return (i, u * a.Z + v * b.Z + (1 - u - v) * c.Z);
            }
        }

        private int FindGround(Vector3 pos, float maxDistance, out float height)
        {
            var found = -1;
            height = 0;
            foreach (var (triangle, z) in GetSurfaces(pos))
            {
                if (normals[triangle].Z < minNormalZ || Math.Abs(z - pos.Z) > maxDistance) continue;
                maxDistance = Math.Abs(z - pos.Z);
                height = z;
                found = triangle;
            }
            return found;
        }

        public bool TryGetHeight(Vector3 pos, float maxDistance, out float height) => FindGround(pos, maxDistance, out height) >= 0;

        public bool IsInterior(Vector3 pos)
        {
            var triangle = FindGround(pos, 0.5f, out _);
            return triangle >= 0 && Collision.Materials[triangle].RoomId > 0;
        }

        public bool IsCovered(Vector3 pos, float height)
        {
            foreach (var (triangle, z) in GetSurfaces(pos))
            {
                if (z > pos.Z + height && !Collision.Water[triangle]) return true;
            }
            return false;
        }
    }

    /// <summary>Checks if there's any collision between two positions, apart from water.</summary>
    private sealed class RayLookup
    {
        private const float BinSize = 2.0f;
        private readonly NavMeshCollision collision;
        private readonly Dictionary<(int, int), List<int>> bins = new Dictionary<(int, int), List<int>>();

        public RayLookup(NavMeshCollision collision)
        {
            this.collision = collision;
            for (int i = 0; i < collision.TriangleCount; i++)
            {
                if (collision.Water[i]) continue;
                var a = collision.Vertices[i * 3];
                var b = collision.Vertices[i * 3 + 1];
                var c = collision.Vertices[i * 3 + 2];
                var (x1, y1) = GetBin(Vector3.Min(a, Vector3.Min(b, c)));
                var (x2, y2) = GetBin(Vector3.Max(a, Vector3.Max(b, c)));
                for (int y = y1; y <= y2; y++)
                {
                    for (int x = x1; x <= x2; x++)
                    {
                        if (!bins.TryGetValue((x, y), out var bin)) bins[(x, y)] = bin = new List<int>();
                        bin.Add(i);
                    }
                }
            }
        }

        private static (int, int) GetBin(Vector3 pos) => ((int)MathF.Floor(pos.X / BinSize), (int)MathF.Floor(pos.Y / BinSize));

        public bool IsBlocked(Vector3 from, Vector3 to)
        {
            var min = Vector3.Min(from, to);
            var max = Vector3.Max(from, to);
            var (x1, y1) = GetBin(min);
            var (x2, y2) = GetBin(max);
            var direction = to - from;
            for (int y = y1; y <= y2; y++)
            {
                for (int x = x1; x <= x2; x++)
                {
                    if (!bins.TryGetValue((x, y), out var bin)) continue;
                    foreach (var i in bin)
                    {
                        var a = collision.Vertices[i * 3];
                        var b = collision.Vertices[i * 3 + 1];
                        var c = collision.Vertices[i * 3 + 2];
                        if (Math.Max(a.Z, Math.Max(b.Z, c.Z)) < min.Z || Math.Min(a.Z, Math.Min(b.Z, c.Z)) > max.Z) continue;
                        var edge1 = b - a;
                        var edge2 = c - a;
                        var cross = Vector3.Cross(direction, edge2);
                        var det = Vector3.Dot(edge1, cross);
                        if (Math.Abs(det) < 1e-9f) continue;
                        var offset = from - a;
                        var u = Vector3.Dot(offset, cross) / det;
                        if (u < 0 || u > 1) continue;
                        var cross2 = Vector3.Cross(offset, edge1);
                        var v = Vector3.Dot(direction, cross2) / det;
                        if (v < 0 || u + v > 1) continue;
                        var t = Vector3.Dot(edge2, cross2) / det;
                        if (t >= 0 && t <= 1) return true;
                    }
                }
            }
            return false;
        }
    }

    /// <summary>Finds the distance to the edges that don't lead anywhere.</summary>
    private sealed class WallLookup
    {
        private const float BinSize = 8.0f; //more than the largest distance
        private readonly Vector3 min;
        private readonly int size;
        private readonly List<(Vector3, Vector3)>?[] bins;

        public WallLookup(Vector3 min, float length)
        {
            this.min = min;
            size = (int)Math.Ceiling(length / BinSize);
            bins = new List<(Vector3, Vector3)>?[size * size];
        }

        private int GetBin(float value) => Math.Clamp((int)(value / BinSize), 0, size - 1);

        public void Add(Vector3 a, Vector3 b)
        {
            var from = Vector3.Min(a, b) - min;
            var to = Vector3.Max(a, b) - min;
            for (int y = GetBin(from.Y); y <= GetBin(to.Y); y++)
            {
                for (int x = GetBin(from.X); x <= GetBin(to.X); x++)
                {
                    (bins[y * size + x] ??= new List<(Vector3, Vector3)>()).Add((a, b));
                }
            }
        }

        public float GetDistance(Vector3 pos, float max)
        {
            var center = pos - min;
            for (int y = GetBin(center.Y - BinSize); y <= GetBin(center.Y + BinSize); y++)
            {
                for (int x = GetBin(center.X - BinSize); x <= GetBin(center.X + BinSize); x++)
                {
                    foreach (var (a, b) in bins[y * size + x] ?? [])
                    {
                        max = Math.Min(max, GetSegmentDistance(pos, a, b));
                    }
                }
            }
            return max;
        }
    }
}
