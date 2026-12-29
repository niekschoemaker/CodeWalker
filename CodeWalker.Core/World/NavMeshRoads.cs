using CodeWalker.GameFiles;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace CodeWalker.World;

/// <summary>Finds out whether a position is on a road, from the vehicle paths. For <see cref="NavMeshGenerator.IsRoad"/>.</summary>
public sealed class NavMeshRoads
{
    private const float BinSize = 32.0f;
    private const float MaxHeight = 2.0f;

    private readonly Dictionary<(int, int), List<Lanes>> bins = new Dictionary<(int, int), List<Lanes>>();

    /// <param name="Left">Distance of the left side to the line between the nodes. Negative when it's on the left.</param>
    private readonly record struct Lanes(Vector3 Start, Vector3 End, float Left, float Right);

    public NavMeshRoads(IEnumerable<YndFile> ynds)
    {
        foreach (var ynd in ynds)
        {
            foreach (var node in ynd?.Nodes ?? [])
            {
                foreach (var link in node?.Links ?? [])
                {
                    if (link?.Node1 == null || link.Node2 == null || link.Node1.IsPedNode || link.Node2.IsPedNode || link.Shortcut || link.LaneCountForward == 0) continue;
                    Add(link);
                }
            }
        }
    }

    private void Add(YndLink link)
    {
        var laneWidth = link.GetLaneWidth();
        var left = link.LaneOffset * laneWidth;
        if (link.LaneCountBackward == 0) left -= link.LaneCountForward * laneWidth * 0.5f; //one way: the nodes are in the middle
        var lanes = new Lanes(link.Node1.Position, link.Node2.Position, left, left + link.LaneCountForward * laneWidth);

        var margin = new Vector3(Math.Max(Math.Abs(lanes.Left), Math.Abs(lanes.Right)));
        var min = (Vector3.Min(lanes.Start, lanes.End) - margin) / BinSize;
        var max = (Vector3.Max(lanes.Start, lanes.End) + margin) / BinSize;
        for (int y = (int)MathF.Floor(min.Y); y <= (int)MathF.Floor(max.Y); y++)
        {
            for (int x = (int)MathF.Floor(min.X); x <= (int)MathF.Floor(max.X); x++)
            {
                if (!bins.TryGetValue((x, y), out var bin)) bins[(x, y)] = bin = new List<Lanes>();
                bin.Add(lanes);
            }
        }
    }

    public bool IsRoad(Vector3 pos)
    {
        if (!bins.TryGetValue(((int)MathF.Floor(pos.X / BinSize), (int)MathF.Floor(pos.Y / BinSize)), out var bin)) return false;
        foreach (var lanes in bin)
        {
            var line = lanes.End - lanes.Start;
            var length = new Vector2(line.X, line.Y).Length();
            if (length < 0.01f) continue;
            var direction = new Vector2(line.X, line.Y) / length;
            var relative = new Vector2(pos.X - lanes.Start.X, pos.Y - lanes.Start.Y);
            var along = Vector2.Dot(relative, direction);
            if (along < 0 || along > length) continue;
            var right = relative.X * direction.Y - relative.Y * direction.X;
            if (right < lanes.Left || right > lanes.Right) continue;
            if (Math.Abs(lanes.Start.Z + line.Z * (along / length) - pos.Z) <= MaxHeight) return true;
        }
        return false;
    }
}
