#nullable enable
using CodeWalker.GameFiles;
using CodeWalker.Project;
using CodeWalker.World;
using CodeWalker.Mathematics;
using System.Numerics;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker
{



    public enum MapSelectionMode
    {
        None = 0,
        Entity = 1,
        EntityExtension = 2,
        ArchetypeExtension = 3,
        TimeCycleModifier = 4,
        CarGenerator = 5,
        Grass = 6,
        WaterQuad = 7,
        Collision = 8,
        NavMesh = 9,
        Path = 10,
        TrainTrack = 11,
        LodLights = 12,
        MloInstance = 13,
        Scenario = 14,
        PopZone = 15,
        Heightmap = 16,
        Watermap = 17,
        Audio = 18,
        Occlusion = 19,
        CalmingQuad = 20,
        WaveQuad = 21,
    }



    /// <summary>An item in the world that can be edited in the project window.</summary>
    public union SelectionItem(
        MapSelection[],
        BoundVertex,
        BoundPolygon,
        Bounds,
        YmapEntityDef,
        YmapCarGen,
        YmapLODLight,
        YmapBoxOccluder,
        YmapOccludeModelTriangle,
        YndNode,
        YnvPoly,
        YnvPoint,
        YnvPortal,
        TrainTrackNode,
        ScenarioNode,
        AudioPlacement);


    [TypeConverter(typeof(ExpandableObjectConverter))]
    public record struct MapSelection
    {
        public WorldForm? WorldForm { get; init; }
        public YmapEntityDef? EntityDef { get; init; }
        public BaseArchetype? Archetype { get; init; }
        public DrawableBase? Drawable { get; init; }
        public DrawableGeometry? Geometry { get; init; }
        public MetaWrapper? EntityExtension { get; init; }
        public MetaWrapper? ArchetypeExtension { get; init; }
        public YmapTimeCycleModifier? TimeCycleModifier { get; init; }
        public YmapCarGen? CarGenerator { get; init; }
        public YmapGrassInstanceBatch? GrassBatch { get; init; }
        public YmapLODLight? LodLight { get; init; }
        public YmapBoxOccluder? BoxOccluder { get; init; }
        public YmapOccludeModelTriangle? OccludeModelTri { get; init; }
        public YmapEntityDef? MloEntityDef { get; init; }
        public MCMloRoomDef? MloRoomDef { get; init; }
        public WaterQuad? WaterQuad { get; init; }
        public WaterCalmingQuad? CalmingQuad { get; init; }
        public WaterWaveQuad? WaveQuad { get; init; }
        public Bounds? CollisionBounds { get; init; }
        public BoundPolygon? CollisionPoly { get; init; }
        public BoundVertex? CollisionVertex { get; init; }
        public YnvPoly? NavPoly { get; init; }
        public YnvPoint? NavPoint { get; init; }
        public YnvPortal? NavPortal { get; init; }
        public YndNode? PathNode { get; init; }
        public YndLink? PathLink { get; init; }
        public TrainTrackNode? TrainTrackNode { get; init; }
        public ScenarioNode? ScenarioNode { get; init; }
        public MCScenarioChainingEdge? ScenarioEdge { get; init; }
        public AudioPlacement? Audio { get; init; }

        public MapSelection[]? MultipleSelectionItems { get; private init; }
        public Vector3 MultipleSelectionCenter { get; set; }
        public Quaternion MultipleSelectionRotation { get; set; }
        public Vector3 MultipleSelectionScale { get; set; }
        public BoundVertex[]? GatheredCollisionVerts { get; private init; } //for collision polys, need to move all the individual vertices instead

        public Vector3 BBOffset { get; init; }
        public Quaternion BBOrientation { get; init; }
        public BoundingBox AABB { get; init; }
        public BoundingSphere BSphere { get; init; }
        public int GeometryIndex { get; init; }
        public Vector3 CamRel { get; init; }
        public float HitDist { get; init; }


        public readonly bool HasValue =>
            (EntityDef != null) ||
            (Archetype != null) ||
            (Drawable != null) ||
            (Geometry != null) ||
            (EntityExtension != null) ||
            (ArchetypeExtension != null) ||
            (TimeCycleModifier != null) ||
            (CarGenerator != null) ||
            (GrassBatch != null) ||
            (WaterQuad != null) ||
            (CalmingQuad != null) ||
            (WaveQuad != null) ||
            (CollisionBounds != null) ||
            (CollisionPoly != null) ||
            (CollisionVertex != null) ||
            (NavPoly != null) ||
            (NavPoint != null) ||
            (NavPortal != null) ||
            (PathNode != null) ||
            (TrainTrackNode != null) ||
            (LodLight != null) ||
            (BoxOccluder != null) ||
            (OccludeModelTri != null) ||
            (MloEntityDef != null) ||
            (ScenarioNode != null) ||
            (Audio != null) ||
            (MloRoomDef != null);

        public readonly bool HasHit => HitDist < float.MaxValue;


        /// <summary>
        /// The most specific item that is selected, or null when there is nothing the project window can edit.
        /// Several can be set at once: a collision vertex also has its poly, bounds and entity.
        /// </summary>
        public readonly SelectionItem GetItem() => this switch
        {
            { MultipleSelectionItems: { } items } => items,
            { CollisionVertex: { } vertex } => vertex,
            { CollisionPoly: { } poly } => poly,
            { CollisionBounds: { } bounds } => bounds,
            { EntityDef: { } entity } => entity,
            { CarGenerator: { } cargen } => cargen,
            { LodLight: { } lodlight } => lodlight,
            { BoxOccluder: { } box } => box,
            { OccludeModelTri: { } tri } => tri,
            { PathNode: { } node } => node,
            { NavPoly: { } poly } => poly,
            { NavPoint: { } point } => point,
            { NavPortal: { } portal } => portal,
            { TrainTrackNode: { } node } => node,
            { ScenarioNode: { } node } => node,
            { Audio: { } audio } => audio,
            _ => default,
        };

        public readonly bool CheckForChanges(in MapSelection mhit)
        {
            return (EntityDef != mhit.EntityDef)
                || (Archetype != mhit.Archetype)
                || (Drawable != mhit.Drawable)
                || (TimeCycleModifier != mhit.TimeCycleModifier)
                || (ArchetypeExtension != mhit.ArchetypeExtension)
                || (EntityExtension != mhit.EntityExtension)
                || (CarGenerator != mhit.CarGenerator)
                || (MloEntityDef != mhit.MloEntityDef)
                || (LodLight != mhit.LodLight)
                || (GrassBatch != mhit.GrassBatch)
                || (BoxOccluder != mhit.BoxOccluder)
                || (OccludeModelTri != mhit.OccludeModelTri)
                || (WaterQuad != mhit.WaterQuad)
                || (CalmingQuad != mhit.CalmingQuad)
                || (WaveQuad != mhit.WaveQuad)
                || (CollisionBounds != mhit.CollisionBounds)
                || (CollisionPoly != mhit.CollisionPoly)
                || (CollisionVertex != mhit.CollisionVertex)
                || (NavPoly != mhit.NavPoly)
                || (NavPoint != mhit.NavPoint)
                || (NavPortal != mhit.NavPortal)
                || (PathNode != mhit.PathNode)
                || (TrainTrackNode != mhit.TrainTrackNode)
                || (ScenarioNode != mhit.ScenarioNode)
                || (Audio != mhit.Audio)
                || (MloRoomDef != mhit.MloRoomDef);
        }
        public readonly bool CheckForChanges()
        {
            return (EntityDef != null)
                || (Archetype != null)
                || (Drawable != null)
                || (TimeCycleModifier != null)
                || (ArchetypeExtension != null)
                || (EntityExtension != null)
                || (CarGenerator != null)
                || (MloEntityDef != null)
                || (LodLight != null)
                || (GrassBatch != null)
                || (BoxOccluder != null)
                || (OccludeModelTri != null)
                || (WaterQuad != null)
                || (CalmingQuad != null)
                || (WaveQuad != null)
                || (CollisionBounds != null)
                || (CollisionPoly != null)
                || (CollisionVertex != null)
                || (NavPoly != null)
                || (NavPoint != null)
                || (NavPortal != null)
                || (PathNode != null)
                || (PathLink != null)
                || (TrainTrackNode != null)
                || (ScenarioNode != null)
                || (Audio != null)
                || (MloRoomDef != null);
        }


        /// <summary>A copy with nothing selected. WorldForm, MloRoomDef, BSphere and the BB transform are kept.</summary>
        public readonly MapSelection Cleared()
        {
            return this with
            {
                EntityDef = null,
                Archetype = null,
                Drawable = null,
                Geometry = null,
                EntityExtension = null,
                ArchetypeExtension = null,
                TimeCycleModifier = null,
                CarGenerator = null,
                GrassBatch = null,
                BoxOccluder = null,
                OccludeModelTri = null,
                WaterQuad = null,
                CalmingQuad = null,
                WaveQuad = null,
                CollisionBounds = null,
                CollisionPoly = null,
                CollisionVertex = null,
                NavPoly = null,
                NavPoint = null,
                NavPortal = null,
                PathNode = null,
                PathLink = null,
                TrainTrackNode = null,
                LodLight = null,
                MloEntityDef = null,
                ScenarioNode = null,
                ScenarioEdge = null,
                Audio = null,
                MultipleSelectionItems = null,
                MultipleSelectionCenter = Vector3.Zero,
                MultipleSelectionRotation = Quaternion.Identity,
                MultipleSelectionScale = Vector3.One,
                GatheredCollisionVerts = null,
                AABB = new BoundingBox(),
                GeometryIndex = 0,
                CamRel = Vector3.Zero,
                HitDist = float.MaxValue,
            };
        }

        public readonly string GetNameString(string defval)
        {
            string name = defval;
            var ename = (EntityDef != null) ? EntityDef._CEntityDef.archetypeName.ToString() : string.Empty;
            var enamec = ename + ((!string.IsNullOrEmpty(ename)) ? ": " : "");
            if (MultipleSelectionItems is not null)
            {
                name = "Multiple items";
            }
            else if (CollisionVertex is not null)
            {
                name =
                    $"{enamec}Vertex {CollisionVertex.Index}{(CollisionBounds is not null ? (": " + CollisionBounds.GetName()) : string.Empty)}";
            }
            else if (CollisionPoly is not null)
            {
                name =
                    $"{enamec}Poly {CollisionPoly.Index}{(CollisionBounds is not null ? (": " + CollisionBounds.GetName()) : string.Empty)}";
            }
            else if (CollisionBounds is not null)
            {
                name = enamec + CollisionBounds.GetName();
            }
            else if (EntityDef is not null)
            {
                name = ename;
            }
            else if (Archetype is not null)
            {
                name = Archetype.Hash.ToString();
            }
            else if (TimeCycleModifier is not null)
            {
                name = TimeCycleModifier.CTimeCycleModifier.name.ToString();
            }
            else if (CarGenerator is not null)
            {
                name = $"{(CarGenerator.Ymap?.Name ?? "")}: {CarGenerator.NameString()}";
            }
            else if (GrassBatch is not null)
            {
                name = $"{(GrassBatch.Ymap?.Name ?? "")}: {GrassBatch.Archetype?.Name}" ?? "";
            }
            else if (LodLight is not null)
            {
                name = $"{(LodLight.Ymap?.Name ?? "")}: {LodLight.Index}";
            }
            else if (BoxOccluder is not null)
            {
                name = $"BoxOccluder {(BoxOccluder.Ymap?.Name ?? "")}: {BoxOccluder.Index}";
            }
            else if (OccludeModelTri is not null)
            {
                name =
                    $"OccludeModel {(OccludeModelTri.Ymap?.Name ?? "")}: {(OccludeModelTri.Model?.Index ?? 0)}:{OccludeModelTri.Index}";
            }
            else if (WaterQuad is not null)
            {
                name = $"WaterQuad {WaterQuad}";
            }
            else if (CalmingQuad != null)
            {
                name = $"WaterCalmingQuad {CalmingQuad}";
            }
            else if (WaveQuad != null)
            {
                name = $"WaterWaveQuad {WaveQuad}";
            }
            else if (NavPoly != null)
            {
                name = $"NavPoly {NavPoly}";
            }
            else if (NavPoint != null)
            {
                name = $"NavPoint {NavPoint}";
            }
            else if (NavPortal != null)
            {
                name = $"NavPortal {NavPortal}";
            }
            else if (PathNode != null)
            {
                name = $"PathNode {PathNode.AreaID}.{PathNode.NodeID}"; //+ FloatUtil.GetVector3String(PathNode.Position);
            }
            else if (TrainTrackNode != null)
            {
                name = $"TrainTrackNode {FloatUtil.GetVector3String(TrainTrackNode.Position)}";
            }
            else if (ScenarioNode != null)
            {
                name = ScenarioNode.ToString();
            }
            else if (Audio != null)
            {
                name = $"{Audio.ShortTypeName} {Audio.GetNameString()}";// FloatUtil.GetVector3String(Audio.InnerPos);
            }
            if (MloRoomDef != null)
            {
                name = $"MloRoomDef {MloRoomDef.RoomName}";
            }
            if (EntityExtension != null)
            {
                name += $": {EntityExtension.Name}";
            }
            if (ArchetypeExtension != null)
            {
                name += $": {ArchetypeExtension.Name}";
            }
            return name;
        }

        public readonly string GetFullNameString(string defval)
        {
            var name = GetNameString(defval);
            if (Geometry != null)
            {
                name += $" ({GeometryIndex})";
            }
            return name;
        }


        public readonly bool CanMarkUndo()
        {
            if (MultipleSelectionItems != null) return true;
            if (EntityDef != null) return true;
            if (CarGenerator != null) return true;
            if (LodLight != null) return true;
            if (BoxOccluder != null) return true;
            if (OccludeModelTri != null) return true;
            if (CollisionBounds != null) return true;
            if (CollisionPoly != null) return true;
            if (CollisionVertex != null) return true;
            if (PathNode != null) return true;
            //if (NavPoly != null) return true;
            if (NavPoint != null) return true;
            if (NavPortal != null) return true;
            if (TrainTrackNode != null) return true;
            if (ScenarioNode != null) return true;
            if (Audio != null) return true;
            return false;
        }
        public readonly UndoStep? CreateUndoStep(WidgetMode mode, Vector3 startPos, Quaternion startRot, Vector3 startScale, WorldForm wf, bool editPivot)
        {
            if (MultipleSelectionItems is not null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new MultiPositionUndoStep(this, startPos, wf);
                    case WidgetMode.Rotation:
                        return new MultiRotationUndoStep(this, startRot, wf);
                    case WidgetMode.Scale:
                        return new MultiScaleUndoStep(this, startScale, wf);
                    case WidgetMode.Default:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (CollisionVertex != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new CollisionVertexPositionUndoStep(CollisionVertex, EntityDef, startPos, wf);
                    case WidgetMode.Default:
                    case WidgetMode.Rotation:
                    case WidgetMode.Scale:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (CollisionPoly != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new CollisionPolyPositionUndoStep(CollisionPoly, EntityDef, startPos, wf);
                    case WidgetMode.Rotation:
                        return new CollisionPolyRotationUndoStep(CollisionPoly, EntityDef, startRot, wf);
                    case WidgetMode.Scale:
                        return new CollisionPolyScaleUndoStep(CollisionPoly, startScale, wf);
                    case WidgetMode.Default:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (CollisionBounds != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new CollisionPositionUndoStep(CollisionBounds, EntityDef, startPos, wf);
                    case WidgetMode.Rotation:
                        return new CollisionRotationUndoStep(CollisionBounds, EntityDef, startRot, wf);
                    case WidgetMode.Scale:
                        return new CollisionScaleUndoStep(CollisionBounds, startScale, wf);
                    case WidgetMode.Default:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (EntityDef != null)
            {
                if (editPivot)
                {
                    switch (mode)
                    {
                        case WidgetMode.Position:
                            return new EntityPivotPositionUndoStep(EntityDef, startPos);
                        case WidgetMode.Rotation:
                            return new EntityPivotRotationUndoStep(EntityDef, startRot);
                        case WidgetMode.Default:
                        case WidgetMode.Scale:
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                    }
                }
                else
                {
                    switch (mode)
                    {
                        case WidgetMode.Position:
                            return new EntityPositionUndoStep(EntityDef, startPos);
                        case WidgetMode.Rotation:
                            return new EntityRotationUndoStep(EntityDef, startRot);
                        case WidgetMode.Scale:
                            return new EntityScaleUndoStep(EntityDef, startScale);
                        case WidgetMode.Default:
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                    }
                }
            }
            else if (CarGenerator != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new CarGenPositionUndoStep(CarGenerator, startPos);
                    case WidgetMode.Rotation:
                        return new CarGenRotationUndoStep(CarGenerator, startRot);
                    case WidgetMode.Scale:
                        return new CarGenScaleUndoStep(CarGenerator, startScale);
                    case WidgetMode.Default:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (LodLight != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new LodLightPositionUndoStep(LodLight, startPos);
                    case WidgetMode.Rotation:
                        return new LodLightRotationUndoStep(LodLight, startRot);
                    case WidgetMode.Scale:
                        return new LodLightScaleUndoStep(LodLight, startScale);
                    case WidgetMode.Default:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (BoxOccluder != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new BoxOccluderPositionUndoStep(BoxOccluder, startPos);
                    case WidgetMode.Rotation:
                        return new BoxOccluderRotationUndoStep(BoxOccluder, startRot);
                    case WidgetMode.Scale:
                        return new BoxOccluderScaleUndoStep(BoxOccluder, startScale);
                    case WidgetMode.Default:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (OccludeModelTri != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new OccludeModelTriPositionUndoStep(OccludeModelTri, startPos);
                    case WidgetMode.Rotation:
                        return new OccludeModelTriRotationUndoStep(OccludeModelTri, startRot);
                    case WidgetMode.Scale:
                        return new OccludeModelTriScaleUndoStep(OccludeModelTri, startScale);
                    case WidgetMode.Default:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (PathNode != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position:
                        return new PathNodePositionUndoStep(PathNode, startPos, wf);
                    case WidgetMode.Default:
                    case WidgetMode.Rotation:
                    case WidgetMode.Scale:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (NavPoly != null)
            {
                //todo...
            }
            else if (NavPoint != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position: return new NavPointPositionUndoStep(NavPoint, startPos, wf);
                    case WidgetMode.Rotation: return new NavPointRotationUndoStep(NavPoint, startRot, wf);
                    case WidgetMode.Default:
                    case WidgetMode.Scale:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (NavPortal != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position: return new NavPortalPositionUndoStep(NavPortal, startPos, wf);
                    case WidgetMode.Rotation: return new NavPortalRotationUndoStep(NavPortal, startRot, wf);
                    case WidgetMode.Default:
                    case WidgetMode.Scale:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (TrainTrackNode != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position: return new TrainTrackNodePositionUndoStep(TrainTrackNode, startPos, wf);
                    case WidgetMode.Default:
                    case WidgetMode.Rotation:
                    case WidgetMode.Scale:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (ScenarioNode != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position: return new ScenarioNodePositionUndoStep(ScenarioNode, startPos, wf);
                    case WidgetMode.Rotation: return new ScenarioNodeRotationUndoStep(ScenarioNode, startRot, wf);
                    case WidgetMode.Default:
                    case WidgetMode.Scale:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            else if (Audio != null)
            {
                switch (mode)
                {
                    case WidgetMode.Position: return new AudioPositionUndoStep(Audio, startPos);
                    case WidgetMode.Rotation: return new AudioRotationUndoStep(Audio, startRot);
                    case WidgetMode.Default:
                    case WidgetMode.Scale:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
                }
            }
            return null;
        }

        public readonly bool CanShowWidget =>
            MultipleSelectionItems != null || EntityDef != null || CarGenerator != null || LodLight != null ||
            BoxOccluder != null || OccludeModelTri != null || NavPoly != null || CollisionVertex != null ||
            CollisionPoly != null || CollisionBounds != null || NavPoint != null || NavPortal != null ||
            PathNode != null || TrainTrackNode != null || ScenarioNode != null || Audio != null;

        public readonly Vector3 WidgetPosition
        {
            get
            {
                if (MultipleSelectionItems != null)
                {
                    return MultipleSelectionCenter;
                }
                else if (CollisionVertex != null)
                {
                    if (EntityDef != null)
                        return EntityDef.Position + EntityDef.Orientation.Multiply(CollisionVertex.Position);
                    return CollisionVertex.Position;
                }
                else if (CollisionPoly != null)
                {
                    if (EntityDef != null)
                        return EntityDef.Position + EntityDef.Orientation.Multiply(CollisionPoly.Position);
                    return CollisionPoly.Position;
                }
                else if (CollisionBounds != null)
                {
                    if (EntityDef != null)
                        return EntityDef.Position + EntityDef.Orientation.Multiply(CollisionBounds.Position);
                    return CollisionBounds.Position;
                }
                else if (EntityDef != null)
                {
                    return EntityDef.WidgetPosition;
                }
                else if (CarGenerator != null)
                {
                    return CarGenerator.Position;
                }
                else if (LodLight != null)
                {
                    return LodLight.Position;
                }
                else if (BoxOccluder != null)
                {
                    return BoxOccluder.Position;
                }
                else if (OccludeModelTri != null)
                {
                    return OccludeModelTri.Center;
                }
                else if (NavPoly != null)
                {
                    return NavPoly.Position;
                }
                else if (NavPoint != null)
                {
                    return NavPoint.Position;
                }
                else if (NavPortal != null)
                {
                    return NavPortal.Position;
                }
                else if (PathNode != null)
                {
                    return PathNode.Position;
                }
                else if (TrainTrackNode != null)
                {
                    return TrainTrackNode.Position;
                }
                else if (ScenarioNode != null)
                {
                    return ScenarioNode.Position;
                }
                else if (Audio != null)
                {
                    return Audio.InnerPos;
                }
                return Vector3.Zero;
            }
        }
        public readonly Quaternion WidgetRotation
        {
            get
            {
                if (MultipleSelectionItems != null)
                {
                    return MultipleSelectionRotation;
                }
                else if (CollisionVertex != null)
                {
                    if (EntityDef != null)
                        return EntityDef.Orientation;
                    return Quaternion.Identity;
                }
                else if (CollisionPoly != null)
                {
                    if (EntityDef != null)
                        return CollisionPoly.Orientation * EntityDef.Orientation;
                    return CollisionPoly.Orientation;
                }
                else if (CollisionBounds != null)
                {
                    if (EntityDef != null)
                        return CollisionBounds.Orientation * EntityDef.Orientation;
                    return CollisionBounds.Orientation;
                }
                else if (EntityDef != null)
                {
                    return EntityDef.WidgetOrientation;
                }
                else if (CarGenerator != null)
                {
                    return CarGenerator.Orientation;
                }
                else if (LodLight != null)
                {
                    return LodLight.Orientation;
                }
                else if (BoxOccluder != null)
                {
                    return BoxOccluder.Orientation;
                }
                else if (OccludeModelTri != null)
                {
                    return OccludeModelTri.Orientation;
                }
                else if (NavPoly != null)
                {
                    return Quaternion.Identity;
                }
                else if (NavPoint != null)
                {
                    return NavPoint.Orientation;
                }
                else if (NavPortal != null)
                {
                    return NavPortal.Orientation;
                }
                else if (PathNode != null)
                {
                    return Quaternion.Identity;
                }
                else if (TrainTrackNode != null)
                {
                    return Quaternion.Identity;
                }
                else if (ScenarioNode != null)
                {
                    return ScenarioNode.Orientation;
                }
                else if (Audio != null)
                {
                    return Audio.Orientation;
                }
                return Quaternion.Identity;
            }
        }
        public readonly WidgetAxis WidgetRotationAxes
        {
            get
            {
                if (MultipleSelectionItems != null)
                {
                    return WidgetAxis.XYZ;
                }
                else if (CollisionVertex != null)
                {
                    return WidgetAxis.None;
                }
                else if (CollisionPoly != null)
                {
                    return WidgetAxis.XYZ;
                }
                else if (CollisionBounds != null)
                {
                    return WidgetAxis.XYZ;
                }
                else if (EntityDef != null)
                {
                    return WidgetAxis.XYZ;
                }
                else if (CarGenerator != null)
                {
                    return WidgetAxis.Z;
                }
                else if (LodLight != null)
                {
                    return WidgetAxis.XYZ;
                }
                else if (BoxOccluder != null)
                {
                    return WidgetAxis.Z;
                }
                else if (OccludeModelTri != null)
                {
                    return WidgetAxis.XYZ;
                }
                else if (NavPoly != null)
                {
                    return WidgetAxis.XYZ;
                }
                else if (NavPoint != null)
                {
                    return WidgetAxis.Z;
                }
                else if (NavPortal != null)
                {
                    return WidgetAxis.Z;
                }
                else if (PathNode != null)
                {
                    return WidgetAxis.None;
                }
                else if (TrainTrackNode != null)
                {
                    return WidgetAxis.None;
                }
                else if (ScenarioNode != null)
                {
                    return WidgetAxis.Z;
                }
                else if (Audio != null)
                {
                    return WidgetAxis.Z;
                }
                return WidgetAxis.None;
            }
        }
        public readonly Vector3 WidgetScale
        {
            get
            {
                if (MultipleSelectionItems != null)
                {
                    return MultipleSelectionScale;
                }
                if (CollisionVertex != null)
                {
                    return Vector3.One;
                }
                if (CollisionPoly != null)
                {
                    return CollisionPoly.Scale;
                }
                if (CollisionBounds != null)
                {
                    return CollisionBounds.Scale;
                }
                if (EntityDef != null)
                {
                    return EntityDef.Scale;
                }
                if (CarGenerator != null)
                {
                    return new Vector3(CarGenerator.CCarGen.perpendicularLength);
                }
                if (LodLight != null)
                {
                    return LodLight.Scale;
                }
                if (BoxOccluder != null)
                {
                    return BoxOccluder.Size;
                }
                if (OccludeModelTri != null)
                {
                    return OccludeModelTri.Scale;
                }
                if (NavPoly != null)
                {
                    return Vector3.One;
                }
                if (NavPoint != null)
                {
                    return Vector3.One;
                }
                if (NavPortal != null)
                {
                    return Vector3.One;
                }
                if (PathNode != null)
                {
                    return Vector3.One;
                }
                if (TrainTrackNode != null)
                {
                    return Vector3.One;
                }
                if (ScenarioNode != null)
                {
                    return Vector3.One;
                }
                if (Audio != null)
                {
                    return Vector3.One;
                }
                return Vector3.One;
            }
        }
        public readonly bool WidgetScaleLockXY
        {
            get
            {
                if (MultipleSelectionItems != null)
                {
                    for (int i = 0; i < MultipleSelectionItems.Length; i++)
                    {
                        if ((MultipleSelectionItems[i].EntityDef != null) && (MultipleSelectionItems[i].CollisionBounds == null))
                            return true;
                    }
                    return false;
                }
                if (BoxOccluder != null)
                {
                    return false;
                }
                if (OccludeModelTri != null)
                {
                    return false;
                }
                if (CollisionBounds != null)
                {
                    return false;
                }
                if (CollisionPoly != null)
                {
                    return false;
                }
                return true;
            }
        }

        public readonly bool CanCopyPaste
        {
            get
            {
                if (MultipleSelectionItems != null)
                {
                    for (int i = 0; i < MultipleSelectionItems.Length; i++)
                    {
                        if (MultipleSelectionItems[i].CanCopyPaste) return true;
                    }
                    return false;
                }
                if (CollisionVertex != null) return false;//can't copy just a vertex..
                if (CollisionPoly != null) return true;
                if (CollisionBounds != null) return true;
                if (EntityDef != null) return true;
                if (CarGenerator != null) return true;
                if (LodLight != null) return true;
                if (BoxOccluder != null) return true;
                if (OccludeModelTri != null) return true;
                if (PathNode != null) return true;
                if (NavPoly != null) return true;
                if (NavPoint != null) return true;
                if (NavPortal != null) return true;
                if (TrainTrackNode != null) return true;
                if (ScenarioNode != null) return true;
                if (Audio?.AmbientZone != null) return true;
                if (Audio?.AmbientRule != null) return true;
                if (Audio?.StaticEmitter != null) return true;
                return false;
            }
        }


        /// <summary>A copy that selects these items, or no multiple items when there are none.</summary>
        public readonly MapSelection WithMultipleSelectionItems(MapSelection[]? items)
        {
            if (items is { Length: 0 })
                items = null;

            BoundVertex[]? gatheredVerts = null;
            var center = Vector3.Zero;
            if (items == null)
                return this with
                {
                    MultipleSelectionItems = items,
                    GatheredCollisionVerts = gatheredVerts,
                    MultipleSelectionCenter = center,
                };

            Dictionary<BoundVertex, int>? collVerts = null;
            foreach (ref readonly var t in items.AsSpan())
            {
                center +=  t.WidgetPosition;
                var collVert =  t.CollisionVertex;
                var collPoly =  t.CollisionPoly;
                if (collVert != null)
                {
                    collVerts ??= new Dictionary<BoundVertex, int>();
                    collVerts[collVert] = collVert.Index;
                }
                else if (collPoly != null)
                {
                    collVerts ??= new Dictionary<BoundVertex, int>();
                    collPoly.GatherVertices(collVerts);
                }
            }
            if (collVerts != null)
            {
                gatheredVerts = [.. collVerts.Keys];
            }
            if (items.Length > 0)
            {
                center *= (1.0f / items.Length);
            }
            return this with
            {
                MultipleSelectionItems = items,
                GatheredCollisionVerts = gatheredVerts,
                MultipleSelectionCenter = center,
            };
        }


        public void SetPosition(Vector3 newpos, bool editPivot)
        {
            if (MultipleSelectionItems != null)
            {
                if (editPivot)
                {
                }
                else
                {
                    var dpos = newpos - MultipleSelectionCenter;// oldpos;
                    if (Vector3.NearEqual(dpos, Vector3.Zero)) return; //nothing moved.. (probably due to snap)
                    YmapEntityDef? ent = null;//hack to use an entity for multple selections... buggy if entities mismatch!!!
                    for (int i = 0; i < MultipleSelectionItems.Length; i++)
                    {
                        var collVert = MultipleSelectionItems[i].CollisionVertex;
                        var collPoly = MultipleSelectionItems[i].CollisionPoly;
                        if ((collVert == null) && (collPoly == null))//skip polys, they use gathered verts
                        {
                            var refpos = MultipleSelectionItems[i].WidgetPosition;
                            MultipleSelectionItems[i].SetPosition(refpos + dpos, false);
                        }
                        ent = MultipleSelectionItems[i].EntityDef ?? ent;
                    }
                    if (ent != null) dpos = Quaternion.Invert(ent.Orientation).Multiply(dpos);
                    if (GatheredCollisionVerts != null)
                    {
                        for (int i = 0; i < GatheredCollisionVerts.Length; i++)
                        {
                            var refpos = GatheredCollisionVerts[i].Position;
                            var vnewpos = refpos + dpos;
                            GatheredCollisionVerts[i].Position = vnewpos;
                        }
                    }
                    MultipleSelectionCenter = newpos;
                }
            }
            else if (CollisionVertex != null)
            {
                if (EntityDef != null) newpos = Quaternion.Invert(EntityDef.Orientation).Multiply(newpos - EntityDef.Position);
                CollisionVertex.Position = newpos;
            }
            else if (CollisionPoly != null)
            {
                if (EntityDef != null) newpos = Quaternion.Invert(EntityDef.Orientation).Multiply(newpos - EntityDef.Position);
                CollisionPoly.Position = newpos;
            }
            else if (CollisionBounds != null)
            {
                if (EntityDef != null) newpos = Quaternion.Invert(EntityDef.Orientation).Multiply(newpos - EntityDef.Position);
                CollisionBounds.Position = newpos;
            }
            else if (EntityDef != null)
            {
                if (editPivot)
                {
                    EntityDef.SetPivotPositionFromWidget(newpos);
                }
                else
                {
                    EntityDef.SetPositionFromWidget(newpos);
                }
            }
            else if (CarGenerator != null)
            {
                CarGenerator.SetPosition(newpos);
            }
            else if (LodLight != null)
            {
                LodLight.SetPosition(newpos);
            }
            else if (BoxOccluder != null)
            {
                BoxOccluder.Position = newpos;
            }
            else if (OccludeModelTri != null)
            {
                OccludeModelTri.Center = newpos;
            }
            else if (PathNode != null)
            {
                var wf = WorldForm ?? throw new InvalidOperationException("A path node can only be moved when WorldForm is set.");
                PathNode.SetYndNodePosition(wf.Space, newpos, out var affectedFiles);
                foreach (var affectedFile in affectedFiles)
                {
                    wf.UpdatePathYndGraphics(affectedFile, false);
                }
            }
            else if (NavPoly != null)
            {
                NavPoly.SetPosition(newpos);
            }
            else if (NavPoint != null)
            {
                NavPoint.SetPosition(newpos);
            }
            else if (NavPortal != null)
            {
                NavPortal.SetPosition(newpos);
            }
            else if (TrainTrackNode != null)
            {
                TrainTrackNode.SetPosition(newpos);
            }
            else if (ScenarioNode != null)
            {
                ScenarioNode.SetPosition(newpos);
            }
            else if (Audio != null)
            {
                Audio.SetPosition(newpos);
            }

        }
        public void SetRotation(Quaternion newrot, bool editPivot)
        {
            if (MultipleSelectionItems != null)
            {
                if (editPivot)
                {
                }
                else
                {
                    var cen = MultipleSelectionCenter;
                    var orinv = Quaternion.Invert(MultipleSelectionRotation);
                    var trans = newrot * orinv;
                    YmapEntityDef? ent = null;//hack to use an entity for multple selections... buggy if entities mismatch!!!
                    for (int i = 0; i < MultipleSelectionItems.Length; i++)
                    {
                        var collVert = MultipleSelectionItems[i].CollisionVertex;
                        var collPoly = MultipleSelectionItems[i].CollisionPoly;
                        if ((collVert == null) && (collPoly == null))//skip polys, they use gathered verts
                        {
                            var refpos = MultipleSelectionItems[i].WidgetPosition;
                            var relpos = refpos - cen;
                            var newpos = trans.Multiply(relpos) + cen;
                            var refori = MultipleSelectionItems[i].WidgetRotation;
                            var newori = trans * refori;
                            MultipleSelectionItems[i].SetPosition(newpos, false);
                            MultipleSelectionItems[i].SetRotation(newori, false);
                        }
                        ent = MultipleSelectionItems[i].EntityDef ?? ent;
                    }
                    var eorinv = (ent != null) ? Quaternion.Invert(ent.Orientation) : Quaternion.Identity;
                    if (GatheredCollisionVerts != null)
                    {
                        for (int i = 0; i < GatheredCollisionVerts.Length; i++)
                        {
                            var refpos = GatheredCollisionVerts[i].Position;
                            var relpos = refpos - cen;
                            var newpos = trans.Multiply(relpos) + cen;
                            if (ent != null)
                            {
                                refpos = ent.Position + ent.Orientation.Multiply(refpos);
                                relpos = refpos - cen;
                                newpos = eorinv.Multiply(trans.Multiply(relpos) + cen - ent.Position);
                            }
                            GatheredCollisionVerts[i].Position = newpos;
                        }
                    }
                    MultipleSelectionRotation = newrot;
                }
            }
            else if (CollisionVertex != null)
            {
                //do nothing, but stop any poly from being rotated also
            }
            else if (CollisionPoly != null)
            {
                if (EntityDef != null) newrot = Quaternion.SafeNormalize(Quaternion.Invert(EntityDef.Orientation) * newrot);
                CollisionPoly.Orientation = newrot;
            }
            else if (CollisionBounds != null)
            {
                if (EntityDef != null) newrot = Quaternion.SafeNormalize(Quaternion.Invert(EntityDef.Orientation) * newrot);
                CollisionBounds.Orientation = newrot;
            }
            else if (EntityDef != null)
            {
                if (editPivot)
                {
                    EntityDef.SetPivotOrientationFromWidget(newrot);
                }
                else
                {
                    EntityDef.SetOrientationFromWidget(newrot);
                }
            }
            else if (CarGenerator != null)
            {
                CarGenerator.SetOrientation(newrot);
            }
            else if (LodLight != null)
            {
                LodLight.SetOrientation(newrot);
            }
            else if (BoxOccluder != null)
            {
                BoxOccluder.Orientation = newrot;
            }
            else if (OccludeModelTri != null)
            {
                OccludeModelTri.Orientation = newrot;
            }
            else if (ScenarioNode != null)
            {
                ScenarioNode.SetOrientation(newrot);
            }
            else if (NavPoint != null)
            {
                NavPoint.SetOrientation(newrot);
            }
            else if (NavPortal != null)
            {
                NavPortal.SetOrientation(newrot);
            }
            else if (Audio != null)
            {
                Audio.SetOrientation(newrot);
            }
        }
        public void SetScale(Vector3 newscale, bool editPivot)
        {
            if (MultipleSelectionItems != null)
            {
                if (editPivot)
                {//editing pivot scale is sort of meaningless..
                }
                else
                {
                    var cen = MultipleSelectionCenter;
                    var ori = MultipleSelectionRotation;
                    var orinv = Quaternion.Invert(ori);
                    var rsca = newscale / MultipleSelectionScale;
                    YmapEntityDef? ent = null;//hack to use an entity for multple selections... buggy if entities mismatch!!!
                    for (int i = 0; i < MultipleSelectionItems.Length; i++)
                    {
                        var collVert = MultipleSelectionItems[i].CollisionVertex;
                        var collPoly = MultipleSelectionItems[i].CollisionPoly;
                        if ((collVert == null) && (collPoly == null))//skip polys, they use gathered verts
                        {
                            var refpos = MultipleSelectionItems[i].WidgetPosition;
                            var relpos = refpos - cen;
                            var newpos = ori.Multiply(orinv.Multiply(relpos) * rsca) + cen;
                            MultipleSelectionItems[i].SetPosition(newpos, false);
                            MultipleSelectionItems[i].SetScale(newscale, false);
                        }
                        ent = MultipleSelectionItems[i].EntityDef ?? ent;
                    }
                    var eorinv = (ent != null) ? Quaternion.Invert(ent.Orientation) : Quaternion.Identity;
                    if (GatheredCollisionVerts != null)
                    {
                        for (int i = 0; i < GatheredCollisionVerts.Length; i++)
                        {
                            var refpos = GatheredCollisionVerts[i].Position;
                            var relpos = refpos - cen;
                            var newpos = ori.Multiply(orinv.Multiply(relpos) * rsca) + cen;
                            if (ent != null)
                            {
                                refpos = ent.Position + ent.Orientation.Multiply(refpos);
                                relpos = refpos - cen;
                                newpos = ori.Multiply(orinv.Multiply(relpos) * rsca) + cen;
                                newpos = eorinv.Multiply(newpos - ent.Position);
                            }
                            GatheredCollisionVerts[i].Position = newpos;
                        }
                    }
                    MultipleSelectionScale = newscale;
                }
            }
            else if (CollisionVertex != null)
            {
                //do nothing, but stop any poly from being scaled also
            }
            else if (CollisionPoly != null)
            {
                CollisionPoly.Scale = newscale;
            }
            else if (CollisionBounds != null)
            {
                CollisionBounds.Scale = newscale;
            }
            else if (EntityDef != null)
            {
                EntityDef.SetScale(newscale);
            }
            else if (CarGenerator != null)
            {
                CarGenerator.SetScale(newscale);
                this = this with { AABB = new BoundingBox(CarGenerator.BBMin, CarGenerator.BBMax) };
            }
            else if (LodLight != null)
            {
                LodLight.SetScale(newscale);
            }
            else if (BoxOccluder != null)
            {
                BoxOccluder.SetSize(newscale);
            }
            else if (OccludeModelTri != null)
            {
                OccludeModelTri.Scale = newscale;
            }
        }



        /// <summary>A copy that selects the collision this ray hit.</summary>
        public readonly MapSelection WithCollisionHit(in SpaceRayIntersectResult hit, Camera camera)
        {
            var position = hit.HitEntity?.Position ?? Vector3.Zero;
            var orientation = hit.HitEntity?.Orientation ?? Quaternion.Identity;
            var camrel = position - camera.Position;
            var trans = hit.HitBounds?.Transform.Translation ?? Vector3.Zero;

            const float vertexDist = 0.1f;
            var vertex = ((hit.HitVertex.Distance < vertexDist) && (hit.HitBounds is BoundGeometry bgeom))
                ? bgeom.GetVertexObject(hit.HitVertex.Index)
                : null;

            return this with
            {
                CollisionPoly = hit.HitPolygon,
                CollisionBounds = hit.HitBounds,
                CollisionVertex = vertex,
                EntityDef = hit.HitEntity,
                Archetype = hit.HitEntity?.Archetype,
                HitDist = hit.HitDist,
                CamRel = camrel + orientation.Multiply(trans),
                BBOffset = trans,
                BBOrientation = hit.HitBounds?.Transform.ToQuaternion() ?? Quaternion.Identity,
                AABB = new BoundingBox(hit.HitBounds?.BoxMin ?? Vector3.Zero, hit.HitBounds?.BoxMax ?? Vector3.Zero),
            };
        }




        public readonly void UpdateGraphics(WorldForm wf)
        {
            if (MultipleSelectionItems != null)
            {
                var pathYnds = new Dictionary<YndFile, int>();
                var navYnvs = new Dictionary<YnvFile, int>();
                var trainTracks = new Dictionary<TrainTrack, int>();
                var scenarioYmts = new Dictionary<YmtFile, int>();
                var bounds = new Dictionary<Bounds, int>();
                var lodlights = new Dictionary<YmapLODLights, int>();
                var boxoccls = new Dictionary<YmapBoxOccluder, int>();
                var occlmods = new Dictionary<YmapOccludeModel, int>();

                foreach (var item in MultipleSelectionItems)
                {
                    if (item.PathNode != null)
                    {
                        pathYnds[item.PathNode.Ynd] = 1;
                    }
                    if (item.NavPoly != null)
                    {
                        navYnvs[item.NavPoly.Ynv] = 1;
                    }
                    if (item.NavPoint != null)
                    {
                        navYnvs[item.NavPoint.Ynv] = 1;
                    }
                    if (item.NavPortal != null)
                    {
                        navYnvs[item.NavPortal.Ynv] = 1;
                    }
                    if (item.TrainTrackNode?.Track is { } track)
                    {
                        trainTracks[track] = 1;
                    }
                    if (item.ScenarioNode != null)
                    {
                        scenarioYmts[item.ScenarioNode.Ymt] = 1;
                    }
                    if (item.CollisionBounds != null)
                    {
                        bounds[item.CollisionBounds] = 1;
                    }
                    if (item.CollisionPoly?.Owner != null)
                    {
                        bounds[item.CollisionPoly.Owner] = 1;
                    }
                    if (item.CollisionVertex?.Owner != null)
                    {
                        bounds[item.CollisionVertex.Owner] = 1;
                    }
                    if (item.LodLight?.LodLights != null)
                    {
                        lodlights[item.LodLight.LodLights] = 1;
                    }
                    if (item.BoxOccluder != null)
                    {
                        boxoccls[item.BoxOccluder] = 1;
                    }
                    if (item.OccludeModelTri?.Model != null)
                    {
                        occlmods[item.OccludeModelTri.Model] = 1;
                    }
                }
                foreach (var kvp in bounds)
                {
                    wf.UpdateCollisionBoundsGraphics(kvp.Key);
                }
                foreach (var kvp in pathYnds)
                {
                    wf.UpdatePathYndGraphics(kvp.Key, false);
                }
                foreach (var kvp in navYnvs)
                {
                    wf.UpdateNavYnvGraphics(kvp.Key, true);
                }
                foreach (var kvp in trainTracks)
                {
                    wf.UpdateTrainTrackGraphics(kvp.Key, false);
                }
                foreach (var kvp in scenarioYmts)
                {
                    wf.UpdateScenarioGraphics(kvp.Key, false);
                }
                foreach (var kvp in lodlights)
                {
                    if ((kvp.Key.LodLights != null) && (kvp.Key.LodLights.Length > 0))
                    {
                        wf.UpdateLodLightGraphics(kvp.Key.LodLights[0]);
                    }
                }
                foreach (var kvp in boxoccls)
                {
                    wf.UpdateBoxOccluderGraphics(kvp.Key);
                }
                foreach (var kvp in occlmods)
                {
                    wf.UpdateOccludeModelGraphics(kvp.Key);
                }
            }
            else
            {
                if (PathNode != null)
                {
                    wf.UpdatePathYndGraphics(PathNode.Ynd, false);
                }
                if (NavPoly != null)
                {
                    wf.UpdateNavYnvGraphics(NavPoly.Ynv, true);
                }
                if (NavPoint != null)
                {
                    wf.UpdateNavYnvGraphics(NavPoint.Ynv, true);
                }
                if (NavPortal != null)
                {
                    wf.UpdateNavYnvGraphics(NavPortal.Ynv, true);
                }
                if (TrainTrackNode?.Track is { } track)
                {
                    wf.UpdateTrainTrackGraphics(track, false);
                }
                if (ScenarioNode != null)
                {
                    wf.UpdateScenarioGraphics(ScenarioNode.Ymt, false);
                }
                if (CollisionVertex?.Owner != null)
                {
                    wf.UpdateCollisionBoundsGraphics(CollisionVertex.Owner);
                }
                else if (CollisionPoly?.Owner != null)
                {
                    wf.UpdateCollisionBoundsGraphics(CollisionPoly.Owner);
                }
                else if (CollisionBounds != null)
                {
                    wf.UpdateCollisionBoundsGraphics(CollisionBounds);
                }
                else if (LodLight != null)
                {
                    wf.UpdateLodLightGraphics(LodLight);
                }
                else if (BoxOccluder != null)
                {
                    wf.UpdateBoxOccluderGraphics(BoxOccluder);
                }
                else if (OccludeModelTri?.Model is { } model)
                {
                    wf.UpdateOccludeModelGraphics(model);
                }
            }
        }

        public static MapSelection FromProjectObject(WorldForm worldForm, object o, object? parent = null)
        {
            const float nrad = 0.5f;
            var ms = new MapSelection
            {
                WorldForm = worldForm
            };
            switch (o)
            {
                case object[] arr:
                {
                    var multi = new MapSelection[arr.Length];
                    for (var i = 0; i < arr.Length; i++)
                    {
                        multi[i] = FromProjectObject(worldForm, arr[i]);
                    }
                    return ms.WithMultipleSelectionItems(multi);
                }
                case YmapEntityDef entity:
                {
                    return ms with
                    {
                        EntityDef = entity,
                        Archetype = entity.Archetype,
                        AABB = new BoundingBox(entity.BBMin, entity.BBMax),
                        MloEntityDef = (entity.MloInstance != null) ? entity : null,
                    };
                }
                case YmapCarGen cargen:
                    return ms with
                    {
                        CarGenerator = cargen,
                        AABB = new BoundingBox(cargen.BBMin, cargen.BBMax),
                    };
                case YmapLODLight lodlight:
                    return ms with
                    {
                        LodLight = lodlight,
                        AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                    };
                case YmapBoxOccluder boxoccl:
                    return ms with
                    {
                        BoxOccluder = boxoccl,
                        AABB = new BoundingBox(boxoccl.BBMin, boxoccl.BBMax),
                    };
                case YmapOccludeModelTriangle occltri:
                    return ms with
                    {
                        OccludeModelTri = occltri,
                        AABB = new BoundingBox(occltri.Box.Minimum, occltri.Box.Maximum),
                    };
                case YmapGrassInstanceBatch batch:
                    return ms with
                    {
                        GrassBatch = batch,
                        AABB = new BoundingBox(batch.AABBMin, batch.AABBMax),
                    };
                case MCMloRoomDef room:
                {
                    if (parent is MloInstanceData instance)
                    {
                        return ms with
                        {
                            MloRoomDef = room,
                            AABB = new BoundingBox(room.BBMin_CW, room.BBMax_CW),
                            BBOffset = instance.Owner.Position,
                            BBOrientation = instance.Owner.Orientation,
                        };
                    }

                    break;
                }
                case Bounds b:
                    return ms with
                    {
                        CollisionBounds = b,
                        AABB = new BoundingBox(b.BoxMin, b.BoxMax),
                    };
                case BoundPolygon p:
                    //ms.AABB = new BoundingBox(p.BoundingBoxMin, p.BoundingBoxMax);
                    return ms with
                    {
                        CollisionPoly = p,
                    };
                case BoundVertex v:
                    //ms.AABB = new BoundingBox(p.BoundingBoxMin, p.BoundingBoxMax);
                    return ms with
                    {
                        CollisionVertex = v,
                    };
                case YnvPoly poly:
                {
                    var cellaabb = poly._RawData.CellAABB;
                    return ms with
                    {
                        NavPoly = poly,
                        AABB = new BoundingBox(cellaabb.Min, cellaabb.Max),
                    };
                }
                case YnvPoint point:
                    return ms with
                    {
                        NavPoint = point,
                        AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                    };
                case YnvPortal portal:
                    return ms with
                    {
                        NavPortal = portal,
                        AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                    };
                case YndNode node:
                    return ms with
                    {
                        PathNode = node,
                        AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                    };
                case YndLink link:
                    return ms with
                    {
                        PathNode = link.Node1,
                        PathLink = link,
                        AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                    };
                case TrainTrackNode tnode:
                    return ms with
                    {
                        TrainTrackNode = tnode,
                        AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                    };
                case ScenarioNode snode:
                    return ms with
                    {
                        ScenarioNode = snode,
                        AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                    };
                case MCScenarioChainingEdge sedge:
                {
                    if (parent is ScenarioNode enode)
                    {
                        return ms with
                        {
                            ScenarioNode = enode,
                            ScenarioEdge = sedge,
                            AABB = new BoundingBox(new Vector3(-nrad), new Vector3(nrad)),
                        };
                    }

                    break;
                }
                case AudioPlacement audio:
                    return ms with
                    {
                        Audio = audio,
                        AABB = new BoundingBox(audio.HitboxMin, audio.HitboxMax),
                        BSphere = new BoundingSphere(audio.Position, audio.HitSphereRad),
                    };
            }
            return ms;
        }



        public readonly override string ToString()
        {
            return GetFullNameString("[Empty]");
        }
    }



}
