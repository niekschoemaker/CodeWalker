using CodeWalker.GameFiles;
using CodeWalker.Mathematics;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace CodeWalker.World;

/// <summary>
/// The collision triangles that a nav mesh is generated from, in world space. Boxes, spheres, capsules and cylinders are
/// turned into triangles too.
/// </summary>
public sealed class NavMeshCollision
{
    /// <summary>Three vertices per triangle, counter clockwise when seen from the solid side.</summary>
    public List<Vector3> Vertices { get; } = new List<Vector3>();
    /// <summary>One material per triangle.</summary>
    public List<BoundMaterial_s> Materials { get; } = new List<BoundMaterial_s>();
    /// <summary>One value per triangle, whether it's the surface of water.</summary>
    public List<bool> Water { get; } = new List<bool>();

    public int TriangleCount => Materials.Count;

    private Vector3 areaMin = new Vector3(float.MinValue);
    private Vector3 areaMax = new Vector3(float.MaxValue);

    /// <summary>Triangles that are completely outside this box are left out from here on.</summary>
    public void SetArea(Vector3 min, Vector3 max)
    {
        areaMin = min;
        areaMax = max;
    }

    public void AddTriangle(Vector3 v1, Vector3 v2, Vector3 v3, BoundMaterial_s material, bool water = false)
    {
        var min = Vector3.Min(v1, Vector3.Min(v2, v3));
        var max = Vector3.Max(v1, Vector3.Max(v2, v3));
        if (!(min.X <= areaMax.X && min.Y <= areaMax.Y && min.Z <= areaMax.Z && max.X >= areaMin.X && max.Y >= areaMin.Y && max.Z >= areaMin.Z))
        { return; } //also skips NaNs
        Vertices.Add(v1);
        Vertices.Add(v2);
        Vertices.Add(v3);
        Materials.Add(material);
        Water.Add(water);
    }

    /// <summary>Adds a horizontal rectangle of water.</summary>
    public void AddWater(float minX, float minY, float maxX, float maxY, float z)
    {
        minX = Math.Max(minX, areaMin.X);
        minY = Math.Max(minY, areaMin.Y);
        maxX = Math.Min(maxX, areaMax.X);
        maxY = Math.Min(maxY, areaMax.Y);
        if (minX >= maxX || minY >= maxY) return;
        var a = new Vector3(minX, minY, z);
        var b = new Vector3(maxX, minY, z);
        var c = new Vector3(maxX, maxY, z);
        var d = new Vector3(minX, maxY, z);
        AddTriangle(a, b, c, default, true);
        AddTriangle(a, c, d, default, true);
    }

    public void AddBounds(Bounds bounds)
    {
        AddBounds(bounds, Matrix4x4.Identity);
    }

    /// <param name="world">Places the bounds in the world, for the bounds of an entity or interior.</param>
    public void AddBounds(Bounds bounds, Matrix4x4 world)
    {
        switch (bounds)
        {
            case null:
                break;
            case BoundComposite composite:
                var children = composite.Children?.DataItems;
                if (children == null) break;
                var hasFlags = false; //without any flags all of it is solid
                foreach (var child in children)
                {
                    hasFlags |= child != null && (child.CompositeFlags1.Flags1 | child.CompositeFlags1.Flags2) != EBoundCompositeFlags.NONE;
                }
                foreach (var child in children)
                {
                    if (child == null) continue;
                    var type = child.CompositeFlags1.Flags1;
                    if ((type & EBoundCompositeFlags.MAP_RIVER) != 0)
                    {
                        AddChild(child, world, true);
                    }
                    else if (!hasFlags || ((child.CompositeFlags1.Flags2 & EBoundCompositeFlags.PED) != 0 && type != EBoundCompositeFlags.FOLIAGE)) //the second flags are what it collides with
                    {
                        AddChild(child, world, false);
                    }
                }
                break;
            default:
                AddChild(bounds, world, false);
                break;
        }
    }

    private void AddChild(Bounds bounds, Matrix4x4 world, bool water)
    {
        if (bounds is BoundComposite)
        {
            AddBounds(bounds, world);
            return;
        }
        if (bounds is BoundGeometry geometry)
        {
            AddGeometry(geometry, world, water);
            return;
        }

        //boxes, spheres, capsules, discs and cylinders: the box is close enough for these
        var min = bounds.BoxMin;
        var max = bounds.BoxMax;
        var half = (max - min) * 0.5f;
        var transform = bounds.Transform * world;
        var material = new BoundMaterial_s { Type = bounds.MaterialIndex };
        AddBox(Vector3.Transform((min + max) * 0.5f, transform),
            Vector3.TransformNormal(new Vector3(half.X, 0, 0), transform),
            Vector3.TransformNormal(new Vector3(0, half.Y, 0), transform),
            Vector3.TransformNormal(new Vector3(0, 0, half.Z), transform), material, water);
    }

    private void AddGeometry(BoundGeometry geometry, Matrix4x4 world, bool water)
    {
        if (geometry.Polygons == null) return;
        Vector3 Vertex(int index) => Vector3.Transform(geometry.GetVertexPos(index), world);

        foreach (var polygon in geometry.Polygons)
        {
            if (polygon == null) continue;
            var material = geometry.GetMaterial(polygon.Index);
            switch (polygon)
            {
                case BoundPolygonTriangle triangle:
                    AddTriangle(Vertex(triangle.vertIndex1), Vertex(triangle.vertIndex2), Vertex(triangle.vertIndex3), material, water);
                    break;
                case BoundPolygonBox box: //its 4 vertices are opposite corners
                    var b1 = Vertex(box.boxIndex1);
                    var b2 = Vertex(box.boxIndex2);
                    var b3 = Vertex(box.boxIndex3);
                    var b4 = Vertex(box.boxIndex4);
                    AddBox((b1 + b2 + b3 + b4) * 0.25f, (b1 + b2 - b3 - b4) * 0.25f, (b1 + b3 - b2 - b4) * 0.25f, (b1 + b4 - b2 - b3) * 0.25f, material, water);
                    break;
                case BoundPolygonSphere sphere:
                    var center = Vertex(sphere.sphereIndex);
                    AddTube(center, center, sphere.sphereRadius, true, material, water);
                    break;
                case BoundPolygonCapsule capsule:
                    AddTube(Vertex(capsule.capsuleIndex1), Vertex(capsule.capsuleIndex2), capsule.capsuleRadius, true, material, water);
                    break;
                case BoundPolygonCylinder cylinder:
                    AddTube(Vertex(cylinder.cylinderIndex1), Vertex(cylinder.cylinderIndex2), cylinder.cylinderRadius, false, material, water);
                    break;
            }
        }
    }

    /// <param name="x">From the center to the middle of a side, like y and z.</param>
    private void AddBox(Vector3 center, Vector3 x, Vector3 y, Vector3 z, BoundMaterial_s material, bool water)
    {
        if (Vector3.Dot(Vector3.Cross(x, y), z) < 0) z = -z; //so all sides face outwards
        AddSide(x, y, z);
        AddSide(-x, z, y);
        AddSide(y, z, x);
        AddSide(-y, x, z);
        AddSide(z, x, y);
        AddSide(-z, y, x);

        void AddSide(Vector3 normal, Vector3 u, Vector3 v)
        {
            var a = center + normal - u - v;
            var b = center + normal + u - v;
            var c = center + normal + u + v;
            var d = center + normal - u + v;
            AddTriangle(a, b, c, material, water);
            AddTriangle(a, c, d, material, water);
        }
    }

    /// <summary>A capsule or cylinder with 8 sides. A sphere is a capsule without length.</summary>
    private void AddTube(Vector3 start, Vector3 end, float radius, bool round, BoundMaterial_s material, bool water)
    {
        const int sides = 8;
        var length = (end - start).Length();
        var axis = (length > 1e-4f) ? (end - start) / length : Vector3.UnitZ;
        var u = Vector3.Normalize(Vector3.Cross(axis, (Math.Abs(axis.Z) < 0.9f) ? Vector3.UnitZ : Vector3.UnitX));
        var v = Vector3.Cross(axis, u);

        //rings from start to end as (distance along the axis, radius)
        const float half = 0.70710678f;
        ReadOnlySpan<Vector2> rings = round
            ? [new Vector2(-radius, 0), new Vector2(-radius * half, radius * half), new Vector2(0, radius), new Vector2(length, radius), new Vector2(length + radius * half, radius * half), new Vector2(length + radius, 0)]
            : [new Vector2(0, 0), new Vector2(0, radius), new Vector2(length, radius), new Vector2(length, 0)];

        for (int r = 1; r < rings.Length; r++)
        {
            var ring1 = rings[r - 1];
            var ring2 = rings[r];
            for (int s = 0; s < sides; s++)
            {
                var a = Point(ring1, s);
                var b = Point(ring1, s + 1);
                var c = Point(ring2, s + 1);
                var d = Point(ring2, s);
                if (ring1.Y > 0) AddTriangle(a, b, c, material, water);
                if (ring2.Y > 0) AddTriangle(a, c, d, material, water);
            }
        }

        Vector3 Point(Vector2 ring, int side)
        {
            var (sin, cos) = MathF.SinCos((side % sides) * MathF.Tau / sides);
            return start + axis * ring.X + (u * cos + v * sin) * ring.Y;
        }
    }
}
