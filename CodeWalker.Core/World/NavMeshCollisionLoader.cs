using CodeWalker.GameFiles;
using CodeWalker.Mathematics;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace CodeWalker.World;

/// <summary>
/// Collects the collision of the map for <see cref="NavMeshGenerator"/>: the static collision, interiors, props that
/// don't move, and water. Loads its own copies of the files, so it can be used while the world view is running.
/// </summary>
public sealed class NavMeshCollisionLoader
{
    private const uint DynamicArchetype = 1 << 17;

    private readonly Space space;
    private readonly GameFileCache cache;
    private readonly Water? water;
    private readonly Dictionary<uint, YbnFile> projectYbns = new Dictionary<uint, YbnFile>();
    private readonly Dictionary<uint, YmapFile> projectYmaps = new Dictionary<uint, YmapFile>();
    private readonly Dictionary<uint, Bounds?> projectModels = new Dictionary<uint, Bounds?>();
    private readonly ConcurrentDictionary<uint, Lazy<Bounds?>> ybns = new ConcurrentDictionary<uint, Lazy<Bounds?>>();
    private readonly ConcurrentDictionary<uint, Lazy<Bounds?>> models = new ConcurrentDictionary<uint, Lazy<Bounds?>>();
    private readonly ConcurrentDictionary<uint, Lazy<YddFile?>> dictionaries = new ConcurrentDictionary<uint, Lazy<YddFile?>>();
    private readonly ConcurrentDictionary<uint, Lazy<List<YmapEntityDef>>> ymaps = new ConcurrentDictionary<uint, Lazy<List<YmapEntityDef>>>();
    private readonly ConcurrentDictionary<string, bool> errors = new ConcurrentDictionary<string, bool>();

    /// <summary>Files that couldn't be loaded, so their collision is missing.</summary>
    public IEnumerable<string> Errors => errors.Keys;

    public NavMeshCollisionLoader(Space space, GameFileCache cache, Water? water)
    {
        this.space = space;
        this.cache = cache;
        this.water = water;
    }

    /// <summary>Uses a loaded file of the project, instead of the one of the game with the same name.</summary>
    public void AddProjectFile(GameFile file)
    {
        var hash = file.RpfFileEntry?.ShortNameHash ?? 0;
        if (hash == 0) hash = JenkHash.GenHashLower(System.IO.Path.GetFileNameWithoutExtension(file.Name ?? string.Empty));
        switch (file)
        {
            case YbnFile ybn when ybn.Bounds != null:
                projectYbns[hash] = ybn;
                break;
            case YmapFile ymap when ymap.AllEntities != null:
                projectYmaps[hash] = ymap;
                break;
            case YdrFile ydr:
                projectModels[hash] = ydr.Drawable?.Bound;
                break;
            case YftFile yft:
                projectModels[hash] = GetBounds(yft);
                break;
            case YddFile ydd:
                foreach (var (name, drawable) in ydd.Dict ?? []) projectModels[name] = drawable.Bound;
                break;
        }
    }

    /// <summary>Gets all collision that overlaps a box. Can be called from several threads.</summary>
    public NavMeshCollision GetCollision(Vector3 min, Vector3 max)
    {
        var collision = new NavMeshCollision();
        collision.SetArea(min, max);

        var items = new List<BoundsStoreItem>();
        space.BoundsStore?.RootNode?.GetItems(ref min, ref max, items); //not from the store itself, as that uses the same list as the world view
        foreach (var hash in items.Select(item => item.Name.Hash).Where(hash => !projectYbns.ContainsKey(hash)).Distinct())
        {
            collision.AddBounds(GetYbn(hash));
        }

        var nodes = new List<MapDataStoreNode>();
        space.MapDataStore?.RootNode?.GetItems(ref min, ref max, nodes);
        var entities = nodes.Where(node => (node.ContentFlags & 1) != 0 && !projectYmaps.ContainsKey(node.Name)) //only ymaps with HD entities
            .Select(node => node.Name.Hash).Distinct().SelectMany(GetYmapEntities)
            .Concat(projectYmaps.Values.SelectMany(GetEntities));

        var interiors = new HashSet<uint>();
        foreach (var entity in entities)
        {
            if (entity.IsMlo) interiors.Add(entity.Archetype.Hash);
            if (entity.BBMin.X > max.X || entity.BBMin.Y > max.Y || entity.BBMax.X < min.X || entity.BBMax.Y < min.Y) continue;
            var bounds = entity.IsMlo ? GetYbn(entity.Archetype.Hash) : GetModel(entity.Archetype);
            if (bounds == null) continue;
            collision.AddBounds(bounds, Matrix4x4.CreateScale(entity.Scale) * Matrix4x4.CreateFromQuaternion(entity.Orientation) * Matrix4x4.CreateTranslation(entity.Position));
        }

        foreach (var (hash, ybn) in projectYbns)
        {
            if (!interiors.Contains(hash)) collision.AddBounds(ybn.Bounds);
        }

        if (water != null)
        {
            foreach (var quad in water.WaterQuads)
            {
                if (quad.z != null) collision.AddWater(quad.minX, quad.minY, quad.maxX, quad.maxY, quad.z.Value);
            }
        }
        return collision;
    }

    private Bounds? GetYbn(uint hash)
    {
        if (projectYbns.TryGetValue(hash, out var project)) return project.Bounds;
        return ybns.GetOrAdd(hash, _ => new Lazy<Bounds?>(() => Load<YbnFile>(cache.GetYbnEntry(hash))?.Bounds)).Value;
    }

    private List<YmapEntityDef> GetYmapEntities(uint hash)
    {
        return ymaps.GetOrAdd(hash, _ => new Lazy<List<YmapEntityDef>>(() =>
        {
            var ymap = Load<YmapFile>(cache.GetYmapEntry(hash));
            if (ymap == null) return [];
            ymap.InitYmapEntityArchetypes(cache);
            return GetEntities(ymap).ToList();
        })).Value;
    }

    private static IEnumerable<YmapEntityDef> GetEntities(YmapFile ymap)
    {
        foreach (var entity in ymap.AllEntities ?? [])
        {
            if (entity?.Archetype == null || !Space.EntityCollisionsEnabled(entity)) continue;
            if (!entity.IsMlo)
            {
                if (IsStatic(entity)) yield return entity;
                continue;
            }
            yield return entity;
            foreach (var child in entity.MloInstance?.Entities ?? [])
            {
                if (child?.Archetype != null && Space.EntityCollisionsEnabled(child) && IsStatic(child)) yield return child;
            }
        }
    }

    /// <summary>Peds walk around props that can move by themselves, so those shouldn't leave a hole.</summary>
    private static bool IsStatic(YmapEntityDef entity)
    {
        return (entity.Archetype.BaseArchetypeDef.flags & DynamicArchetype) == 0;
    }

    private Bounds? GetModel(BaseArchetype archetype)
    {
        if (projectModels.TryGetValue(archetype.Hash, out var project)) return project;
        return models.GetOrAdd(archetype.Hash, _ => new Lazy<Bounds?>(() =>
        {
            uint dictionary = archetype.DrawableDict;
            if (dictionary != 0 && cache.GetYddEntry(dictionary) is { } yddEntry)
            {
                var ydd = dictionaries.GetOrAdd(dictionary, _ => new Lazy<YddFile?>(() => Load<YddFile>(yddEntry))).Value;
                return (ydd?.Dict != null && ydd.Dict.TryGetValue(archetype.Hash, out var drawable)) ? drawable.Bound : null;
            }
            if (cache.GetYdrEntry(archetype.Hash) is { } ydrEntry) return Load<YdrFile>(ydrEntry)?.Drawable?.Bound;
            return Load<YftFile>(cache.GetYftEntry(archetype.Hash)) is { } yft ? GetBounds(yft) : null;
        })).Value;
    }

    private static Bounds? GetBounds(YftFile yft)
    {
        return yft.Fragment?.PhysicsLODGroup?.PhysicsLOD1?.Bound ?? yft.Fragment?.Drawable?.Bound;
    }

    private T? Load<T>(RpfFileEntry? entry) where T : class, PackedFile, new()
    {
        if (entry == null) return null;
        try
        {
            return cache.RpfMan.GetFile<T>(entry);
        }
        catch (Exception ex)
        {
            errors[$"{entry.Name}: {ex.Message}"] = true;
            return null;
        }
    }
}
