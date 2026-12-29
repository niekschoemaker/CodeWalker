using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Xml;

namespace CodeWalker.GameFiles;

/// <summary>
/// Livery textures of a RPF9 vehicle from its brand recipes.
/// The recipes are the unnamed .zmt files of packs.rpf\packs\base\data\vehicles\vehicle_metadata.rpf:
///   recipe hash_FC1C7000 {Name, vehicleType = RPF9 name hash of the model name, Slots[]}
///   -> slot hash_3AACE08D {Slot = Livery, Options[] {Mod}}
///   -> mod hash_0CAEF606 {Features[]}
///   -> livery feature hash_44CC9D8C {DATA} (or sticker hash_86CDF3DF, which this class only counts)
///   -> livery data hash_B07176AB {Name = DATA, hash_4363C5D0 = u64 TTDB texture key}, usually in another .zmt.
/// The strings are encrypted but the hashes are plain, so files are picked by searching their bytes for the type
/// hashes and the vehicle's name hash before converting them to XML.
/// </summary>
public class Rpf9VehicleLivery
{
    public class Livery
    {
        public string Recipe;       // e.g. AMBULANCE_BRAND_VCPARAMEDIC (hash_XXXXXXXX without the string keys)
        public ulong Texture;       // TTDB key of the livery atlas
        public string RecipeFile, DataFile;
        /// <summary>
        /// The DATA record's three paint lists (hash_D6E7BE1F / hash_984CB76A / hash_877C2010, 32 entries each; entry k
        /// of each list is stop 0/1/2 of atlas slot k): the paint names as
        /// written, and their colours (0xAABBGGRR, the Colour of the hash_F1379639 paint of that name in
        /// common_vehicle.zmt; 0 = name not in the paint table).
        /// </summary>
        public string[][] StopNames;
        public uint[][] Stops;
        public string PaintFile;    // where the paint table was read (common_vehicle.zmt)
    }
    public class Result
    {
        public readonly List<Livery> Liveries = new List<Livery>();
        public readonly List<string> StickerRecipes = new List<string>();   // brands made of stickers (placement not decoded)
        public readonly List<string> Errors = new List<string>();
        public int Recipes;
    }

    const uint T_RECIPE = 0xFC1C7000, T_SLOT = 0x3AACE08D, T_MOD = 0x0CAEF606, T_LIVERY = 0x44CC9D8C, T_STICKER = 0x86CDF3DF, T_DATA = 0xB07176AB;
    const uint F_KEY = 0x4363C5D0;
    // livery paints: DATA paint lists (stop 0, 1, 2), list entry hash_825D57AB paint name field, paint table record
    static readonly uint[] F_STOP_LISTS = { 0xD6E7BE1F, 0x984CB76A, 0x877C2010 };
    const uint F_PAINT_NAME = 0x328F860C, T_PAINT = 0xF1379639;
    // wheels
    const uint T_PRESET = 0x51019114, T_SPEC = 0x78814510, T_BASESPEC = 0xE59AA857, T_ELEMENT = 0x77F2B89E, T_ATTACH = 0xCFFA35BD;
    const uint F_PRESET_MODS = 0xE89B8540, F_RECIPE_SPEC = 0x954DEE30, F_AXISANGLE = 0xAEC34EAC;
    /// <summary>Slots of the wheel mods: rims, rims_rear, tyres, tyres_rear, spare_wheels (joaat of each name matches).</summary>
    public static readonly string[] WheelSlots = { "rims", "rims_rear", "tyres", "tyres_rear", "spare_wheels" };

    readonly List<Rpf9FileEntry> recipeFiles = new List<Rpf9FileEntry>(), dataFiles = new List<Rpf9FileEntry>();
    readonly Dictionary<ulong, Result> cache = new Dictionary<ulong, Result>();
    readonly Dictionary<ulong, List<KeyValuePair<Rpf9FileEntry, XmlElement>>> docCache = new Dictionary<ulong, List<KeyValuePair<Rpf9FileEntry, XmlElement>>>();
    Rpf9FileEntry catalogue;   // common_vehicle.zmt: the shared wheel mods
    Dictionary<uint, XmlElement> catMods, catElements, catAttach;
    Dictionary<uint, uint> catPaints;   // paint name hash -> Colour (0xAABBGGRR)
    readonly List<string> catErrors = new List<string>();
    public readonly List<string> Errors = new List<string>();
    public int FileCount { get; private set; }

    /// <summary>Sorts the vehicle_metadata .zmt files into recipe files and livery data files (one pass over their bytes).</summary>
    public Rpf9VehicleLivery(IEnumerable<Rpf9FileEntry> zmts)
    {
        var tr = BitConverter.GetBytes(T_RECIPE);
        var td = BitConverter.GetBytes(T_DATA);
        foreach (var fe in zmts)
        {
            FileCount++;
            if (string.Equals(fe.Name, "common_vehicle.zmt", StringComparison.OrdinalIgnoreCase)) catalogue = fe;
            byte[] d;
            try { d = fe.File.ExtractFile(fe); }
            catch (Exception ex) { Errors.Add(fe.Path + ": " + ex.Message); continue; }
            if (d == null) { Errors.Add("unable to extract " + fe.Path); continue; }
            if (IndexOf(d, tr) >= 0) recipeFiles.Add(fe);
            if (IndexOf(d, td) >= 0) dataFiles.Add(fe);
        }
    }

    /// <summary>Liveries of a vehicle model (name without _hi/_mid/_lod), in recipe order. Cached.</summary>
    public Result Find(string model)
    {
        ulong vh = Rpf9Strings.NameHash(model);
        lock (cache) if (cache.TryGetValue(vh, out var c)) return c;
        var res = new Result();
        var docs = Docs(vh, res.Errors);
        // records by type and name across the files that mention the vehicle
        var mods = new Dictionary<uint, XmlElement>();
        var features = new Dictionary<uint, XmlElement>();
        var recipes = new List<KeyValuePair<Rpf9FileEntry, XmlElement>>();
        foreach (var kv in docs)
            foreach (var it in TopItems(kv.Value))
            {
                uint t = ValueHash(it.GetAttribute("type"));
                uint nm = ValueHash(Child(it, "Name")?.InnerText);
                if (t == T_RECIPE)
                {
                    if (Key(Child(it, "vehicleType")) == vh) recipes.Add(new KeyValuePair<Rpf9FileEntry, XmlElement>(kv.Key, it));
                }
                else if (t == T_MOD) { if (nm != 0 && !mods.ContainsKey(nm)) mods[nm] = it; }
                else if (t == T_LIVERY || t == T_STICKER) { if (nm != 0 && !features.ContainsKey(nm)) features[nm] = it; }
            }
        res.Recipes = recipes.Count;
        var wanted = new List<KeyValuePair<string, uint>>();   // recipe name, DATA hash
        var recipeFile = new Dictionary<string, string>();
        uint livery = Rpf9Psin.Joaat("Livery");
        foreach (var kv in recipes)
        {
            string rname = Child(kv.Value, "Name")?.InnerText?.Trim() ?? "";
            bool sticker = false;
            foreach (var slot in Items(Child(kv.Value, "Slots")))
            {
                if (ValueHash(Child(slot, "Slot")?.InnerText) != livery) continue;
                foreach (var opt in Items(Child(slot, "Options")))
                {
                    if (!mods.TryGetValue(ValueHash(Child(opt, "Mod")?.InnerText), out var mod)) continue;
                    foreach (var fi in Items(Child(mod, "Features")))
                    {
                        if (!features.TryGetValue(ValueHash(fi.InnerText), out var f)) continue;
                        uint ft = ValueHash(f.GetAttribute("type"));
                        if (ft == T_STICKER) sticker = true;
                        else if (ft == T_LIVERY)
                        {
                            uint data = ValueHash(Child(f, "DATA")?.InnerText);
                            if (data != 0) { wanted.Add(new KeyValuePair<string, uint>(rname, data)); recipeFile[rname] = kv.Key.Path; }
                        }
                    }
                }
            }
            if (sticker && !res.StickerRecipes.Contains(rname)) res.StickerRecipes.Add(rname);
        }
        if (wanted.Count > 0)
        {
            var keys = new Dictionary<uint, KeyValuePair<ulong, string>>();
            var stopNames = new Dictionary<uint, string[][]>();
            var need = new HashSet<uint>(wanted.Select(w => w.Value));
            foreach (var fe in dataFiles)
            {
                if (need.Count == 0) break;
                var d = Extract(fe, res.Errors);
                if (d == null || !need.Any(h => IndexOf(d, BitConverter.GetBytes(h)) >= 0)) continue;
                var root = Parse(d, fe, res.Errors);
                if (root == null) continue;
                foreach (var it in TopItems(root))
                {
                    if (ValueHash(it.GetAttribute("type")) != T_DATA) continue;
                    uint nm = ValueHash(Child(it, "Name")?.InnerText);
                    if (!need.Contains(nm)) continue;
                    ulong k = Key(ChildByHash(it, F_KEY));
                    if (k == 0) continue;
                    keys[nm] = new KeyValuePair<ulong, string>(k, fe.Path);
                    stopNames[nm] = F_STOP_LISTS.Select(f => Items(ChildByHash(it, f)).Select(e => ChildByHash(e, F_PAINT_NAME)?.InnerText?.Trim() ?? "").ToArray()).ToArray();
                    need.Remove(nm);
                }
            }
            foreach (var w in wanted)
                if (keys.TryGetValue(w.Value, out var k) && !res.Liveries.Any(l => l.Recipe == w.Key && l.Texture == k.Key))
                    res.Liveries.Add(new Livery { Recipe = w.Key, Texture = k.Key, RecipeFile = recipeFile[w.Key], DataFile = k.Value, StopNames = stopNames[w.Value] });
            if (res.Liveries.Count > 0)
            {
                LoadCatalogue();
                res.Errors.AddRange(catErrors.Take(2));
                foreach (var l in res.Liveries)
                {
                    l.PaintFile = catalogue?.Path;
                    l.Stops = l.StopNames.Select(list => list.Select(n => catPaints != null && catPaints.TryGetValue(ValueHash(n), out var c) ? c : 0u).ToArray()).ToArray();
                }
            }
        }
        lock (cache) cache[vh] = res;
        return res;
    }

    /// <summary>The recipe files that mention the vehicle's name hash, as XML (cached).</summary>
    List<KeyValuePair<Rpf9FileEntry, XmlElement>> Docs(ulong vh, List<string> errors)
    {
        lock (docCache) if (docCache.TryGetValue(vh, out var c)) return c;
        var vb = BitConverter.GetBytes(vh);
        var docs = new List<KeyValuePair<Rpf9FileEntry, XmlElement>>();
        foreach (var fe in recipeFiles)
        {
            var d = Extract(fe, errors);
            if (d == null || IndexOf(d, vb) < 0) continue;
            var root = Parse(d, fe, errors);
            if (root != null) docs.Add(new KeyValuePair<Rpf9FileEntry, XmlElement>(fe, root));
        }
        lock (docCache) docCache[vh] = docs;
        return docs;
    }

    // ------------------------------------------------------------------ wheels

    public class WheelAttach
    {
        public uint Bone;            // joaat(bone name), e.g. wheel_lf
        public Vector3 Axis; // attachInfo hash_AEC34EAC x y z: rotation axis
        public float Angle;          // ... w: angle in radians
        public bool Mirror;
        public string Flags;         // the Flags bitset as written (hash_10B1D7AD on left wheels, hash_FB48A63F on inner ones; meaning not decoded)
    }
    public class WheelMod
    {
        public string Name;          // the mod name (hash_XXXXXXXX)
        public string Slot;          // one of WheelSlots
        public string Label;         // hash_73B59518 (VEHICLEMOD_RIM_...), may be empty
        public readonly List<ulong> Assets = new List<ulong>();   // element Asset: RPF9 name hash of the wheel model
        public readonly List<WheelAttach> Attach = new List<WheelAttach>();
        public string File;
    }
    public class Wheels
    {
        public string Preset;        // the base spec preset used (hash_51019114 Name)
        public readonly List<string> Presets = new List<string>();   // all presets of the vehicle's specs
        public string Spec;
        public float WheelScale, WheelScaleRear;   // base spec record hash_E59AA857 (0 = not found)
        public readonly List<WheelMod> Mods = new List<WheelMod>();
        public readonly List<string> Errors = new List<string>();
        public string RecipeFile, CatalogueFile;
    }

    readonly Dictionary<ulong, Wheels> wheelCache = new Dictionary<ulong, Wheels>();

    /// <summary>
    /// The wheels of a vehicle model: the mods of the first base spec preset (hash_51019114, the one named
    /// &lt;spec&gt;_preset0 when there is one) of the vehicle's spec (recipe hash_954DEE30 / spec record hash_78814510)
    /// whose slot is a wheel slot, looked up in the vehicle's recipe files and then in common_vehicle.zmt. Cached.
    /// </summary>
    public Wheels FindWheels(string model)
    {
        ulong vh = Rpf9Strings.NameHash(model);
        lock (wheelCache) if (wheelCache.TryGetValue(vh, out var c)) return c;
        var res = new Wheels();
        var docs = Docs(vh, res.Errors);
        uint mh = Rpf9Psin.Joaat(model);
        var specs = new HashSet<uint>();
        var mods = new Dictionary<uint, KeyValuePair<string, XmlElement>>();
        var elements = new Dictionary<uint, XmlElement>();
        var attach = new Dictionary<uint, XmlElement>();
        foreach (var kv in docs)
            foreach (var it in TopItems(kv.Value))
            {
                uint t = ValueHash(it.GetAttribute("type"));
                uint nm = ValueHash(Child(it, "Name")?.InnerText);
                if (t == T_RECIPE && Key(Child(it, "vehicleType")) == vh) { uint s = ValueHash(ChildByHash(it, F_RECIPE_SPEC)?.InnerText); if (s != 0) specs.Add(s); }
                else if (t == T_SPEC && Key(Child(it, "vehicleType")) == vh) { if (nm != 0) specs.Add(nm); }
                else if (t == T_BASESPEC && ValueHash(Child(it, "modelName")?.InnerText) == mh)
                {
                    res.WheelScale = Float(Child(it, "wheelScale"));
                    res.WheelScaleRear = Float(Child(it, "wheelScaleRear"));
                }
                else if (t == T_MOD) { if (nm != 0 && !mods.ContainsKey(nm)) mods[nm] = new KeyValuePair<string, XmlElement>(kv.Key.Path, it); }
                else if (t == T_ELEMENT) { if (nm != 0 && !elements.ContainsKey(nm)) elements[nm] = it; }
                else if (t == T_ATTACH) { if (nm != 0 && !attach.ContainsKey(nm)) attach[nm] = it; }
            }
        // presets of the vehicle's specs (a preset's own record is the Item that holds the Spec)
        XmlElement preset = null; string presetFile = null;
        foreach (var kv in docs)
            foreach (var it in TopItems(kv.Value))
            {
                if (ValueHash(it.GetAttribute("type")) != T_PRESET) continue;
                var spec = Text(Child(it, "Spec")?.InnerText);
                if (!specs.Contains(ValueHash(spec))) continue;
                string name = Text(Child(it, "Name")?.InnerText);
                if (res.Presets.Contains(name)) continue;
                res.Presets.Add(name);
                // prefer <spec>_preset0 (by hash: the strings are encrypted in the files)
                bool zero = ValueHash(name) == Rpf9Psin.Joaat(spec + "_preset0");
                if (preset == null || (zero && ValueHash(res.Preset) != Rpf9Psin.Joaat(res.Spec + "_preset0")))
                { preset = it; presetFile = kv.Key.Path; res.Preset = name; res.Spec = spec; }
            }
        if (preset == null) { lock (wheelCache) wheelCache[vh] = res; return res; }
        res.RecipeFile = presetFile;
        var slotHashes = new Dictionary<uint, string>();
        foreach (var s in WheelSlots) slotHashes[Rpf9Psin.Joaat(s)] = s;
        bool catTried = false;
        foreach (var mi in Items(ChildByHash(preset, F_PRESET_MODS)))
        {
            uint mn = ValueHash(mi.InnerText);
            XmlElement mod = null; string file = null;
            if (mods.TryGetValue(mn, out var mk)) { mod = mk.Value; file = mk.Key; }
            else
            {
                if (!catTried) { LoadCatalogue(); catTried = true; res.CatalogueFile = catalogue?.Path; }
                if (catMods != null && catMods.TryGetValue(mn, out mod)) file = catalogue.Path;
            }
            if (mod == null) continue;   // not a wheel mod (the catalogue keeps wheel slots only) or not found
            if (!slotHashes.TryGetValue(ValueHash(Child(mod, "Slot")?.InnerText), out var slot)) continue;
            var wm = new WheelMod { Name = mi.InnerText.Trim(), Slot = slot, Label = ChildByHash(mod, 0x73B59518)?.InnerText?.Trim() ?? "", File = file };
            foreach (var ei in Items(Child(mod, "Elements")))
            {
                uint en = ValueHash(ei.InnerText);
                XmlElement e = null;
                if (!elements.TryGetValue(en, out e)) { LoadCatalogue(); catElements?.TryGetValue(en, out e); }
                ulong a = Key(Child(e, "Asset"));
                if (a != 0) wm.Assets.Add(a);
            }
            foreach (var fi in Items(Child(mod, "Features")))
            {
                uint fn = ValueHash(fi.InnerText);
                XmlElement f = null;
                if (!attach.TryGetValue(fn, out f)) { LoadCatalogue(); catAttach?.TryGetValue(fn, out f); }
                if (f == null) continue;
                var ai = Child(f, "attachInfo");
                var aa = ChildByHash(ai, F_AXISANGLE);
                uint bone = ValueHash(Child(ai, "boneId")?.InnerText);
                if (bone == 0 || aa == null) continue;
                wm.Attach.Add(new WheelAttach
                {
                    Bone = bone,
                    Axis = new Vector3(Attr(aa, "x"), Attr(aa, "y"), Attr(aa, "z")),
                    Angle = Attr(aa, "w"),
                    Mirror = string.Equals(Child(f, "Mirror")?.GetAttribute("value"), "true", StringComparison.OrdinalIgnoreCase),
                    Flags = Child(f, "Flags")?.GetAttribute("bits") ?? "",
                });
            }
            res.Mods.Add(wm);
        }
        if (catTried) res.Errors.AddRange(catErrors);
        lock (wheelCache) wheelCache[vh] = res;
        return res;
    }

    /// <summary>
    /// Merges the wheels into the first item with a RPF9 skeleton: every model of every wheel mod goes on each bone
    /// its attach features name that the skeleton has, transformed (in the bone's space) by
    ///   scale (X negated when Mirror is set) then rotation about the feature's axis by its angle,
    /// with scale = the base spec's wheelScale (front bones wheel_lf* / wheel_rf*) or wheelScaleRear (others) over the
    /// radius of the rim drawn on that bone (rims are modelled at radius 0.5; tyres take their rim's scale). The scale
    /// rule is inferred; rotations and Mirror are drawn as stored.
    /// findModel: wheel model asset (RPF9 name hash) -> its _hi.zdr entry, or null. Returns a status note.
    /// </summary>
    public static string AttachWheels(Wheels w, List<Rpf9Drawable.Item> items, Func<ulong, Rpf9FileEntry> findModel, List<string> notes)
    {
        foreach (var er in w.Errors.Take(2)) notes?.Add("wheels: " + er);
        if (w.Preset == null) return "wheels: no base spec preset (hash_51019114) for this vehicle in vehicle_metadata.rpf";
        if (w.Mods.Count == 0) return "wheels: preset " + w.Preset + " (" + w.RecipeFile + ") lists no rim/tyre mods";
        var host = items.FirstOrDefault(i => Rpf9Drawable.BoneHashMap(i.Drawable?.Skeleton) != null);
        if (host == null) return "wheels: the drawable has no RPF9 skeleton to put them on";
        var skel = host.Drawable.Skeleton;
        var hmap = Rpf9Drawable.BoneHashMap(skel);
        var models = new Dictionary<ulong, Tuple<string, byte[], long, float>>();   // name, data, virtual size, radius (Y/Z half extent)
        Tuple<string, byte[], long, float> Model(ulong asset)
        {
            if (models.TryGetValue(asset, out var m)) return m;
            m = null;
            Rpf9Strings.Names64.TryGetValue(asset, out var an);
            var fe = findModel(asset);
            if (fe == null) { notes?.Add("wheels: model " + (an ?? asset.ToString("x16")) + " (_hi.zdr) not found in the loaded archives (levels.rpf\\levels\\americas\\vehicles\\vehicles_wheels.rpf)"); models[asset] = null; return null; }
            try
            {
                var data = fe.File.ExtractFile(fe);
                if (data != null && Rpf9Drawable.ReadBounds(data, fe.VirtualSize, out var mn, out var mx))
                    m = Tuple.Create(an ?? fe.Name, data, (long)fe.VirtualSize, Math.Max(mx.Y - mn.Y, mx.Z - mn.Z) * 0.5f);
                else notes?.Add("wheels: " + fe.Path + ": no drawable");
            }
            catch (Exception ex) { notes?.Add("wheels: " + fe.Path + ": " + ex.Message); }
            models[asset] = m;
            return m;
        }
        bool Front(uint bone)
        {
            if (!hmap.TryGetValue(bone, out var bi) || bi >= skel.Bones.Items.Length) return true;
            var bn = (skel.Bones.Items[bi].Name ?? "").ToLowerInvariant();
            return bn.StartsWith("wheel_lf") || bn.StartsWith("wheel_rf");
        }
        var rimRadius = new Dictionary<uint, float>();
        foreach (var wm in w.Mods)
            if (wm.Slot.StartsWith("rims") || wm.Slot == "spare_wheels")
                foreach (var a in wm.Assets)
                {
                    var m = Model(a);
                    if (m == null || m.Item4 <= 0) continue;
                    foreach (var at in wm.Attach) if (!rimRadius.ContainsKey(at.Bone)) rimRadius[at.Bone] = m.Item4;
                }
        var parts = new List<Rpf9Drawable.Attachment>();
        var drawn = new List<string>();
        int noBone = 0, noScale = 0;
        foreach (var wm in w.Mods)
            foreach (var a in wm.Assets)
            {
                var m = Model(a);
                if (m == null) continue;
                int n = 0;
                foreach (var at in wm.Attach)
                {
                    if (!hmap.ContainsKey(at.Bone)) { noBone++; continue; }
                    float ws = Front(at.Bone) ? w.WheelScale : w.WheelScaleRear;
                    float s = 1f;
                    if (ws > 0 && rimRadius.TryGetValue(at.Bone, out var rr) && rr > 0) s = ws / rr;
                    else noScale++;
                    var rot = at.Axis.LengthSquared() > 1e-8f ? Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(at.Axis), at.Angle) : Matrix4x4.Identity;
                    parts.Add(new Rpf9Drawable.Attachment
                    {
                        Name = m.Item1, Data = m.Item2, VirtualSize = m.Item3, Bone = at.Bone,
                        Local = Matrix4x4.CreateScale(at.Mirror ? -s : s, s, s) * rot,
                    });
                    n++;
                }
                if (n > 0) drawn.Add(m.Item1 + " x" + n);
            }
        int merged = Rpf9Drawable.Attach(host, parts, notes);
        var inv = CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder();
        sb.Append("wheels: " + merged + " part(s) from preset " + w.Preset + " of " + w.Spec + " (" + w.RecipeFile + (w.Presets.Count > 1 ? ", " + (w.Presets.Count - 1) + " other preset(s) not shown" : "") + ")");
        if (drawn.Count > 0) sb.Append(": " + string.Join(", ", drawn));
        sb.Append("; size = wheelScale " + w.WheelScale.ToString("0.######", inv) + " / rear " + w.WheelScaleRear.ToString("0.######", inv) + " as rim radius (inferred)");
        if (noScale > 0) sb.Append(", " + noScale + " drawn unscaled (no wheelScale or rim radius)");
        sb.Append("; rotations and Mirror drawn as stored (whether the game also flips right-side wheels is not decoded)");
        if (noBone > 0) sb.Append("; " + noBone + " attach point(s) on bones this model lacks");
        return sb.ToString();
    }

    /// <summary>
    /// Reads common_vehicle.zmt once (PRD0, ~73 MB as XML), streaming: keeps the mods with a wheel slot, the
    /// elements and the attach features, by name.
    /// </summary>
    void LoadCatalogue()
    {
        lock (catErrors)
        {
            if (catMods != null || catalogue == null) return;
            var mods = new Dictionary<uint, XmlElement>();
            var elements = new Dictionary<uint, XmlElement>();
            var att = new Dictionary<uint, XmlElement>();
            var paints = new Dictionary<uint, uint>();
            var slots = new HashSet<uint>(WheelSlots.Select(s => Rpf9Psin.Joaat(s)));
            try
            {
                var d = Extract(catalogue, catErrors);
                var xml = d != null ? Rpf9Psin.ToXml(d, catalogue) : null;
                if (string.IsNullOrEmpty(xml)) { catErrors.Add(catalogue.Path + ": no XML"); catPaints = paints; catMods = mods; return; }
                var doc = new XmlDocument();
                var set = new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore };
                using (var xr = XmlReader.Create(new System.IO.StringReader(xml), set))
                {
                    xr.Read();
                    while (!xr.EOF)
                    {
                        if (xr.NodeType == XmlNodeType.Element && xr.Depth == 2 && xr.Name == "Item")
                        {
                            uint t = ValueHash(xr.GetAttribute("type"));
                            if (t == T_PAINT)
                            {
                                var e = (XmlElement)doc.ReadNode(xr);
                                uint nm = ValueHash(Child(e, "Name")?.InnerText);
                                if (nm != 0 && !paints.ContainsKey(nm) && uint.TryParse(Child(e, "Colour")?.GetAttribute("value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var col))
                                    paints[nm] = col;
                                continue;
                            }
                            if (t == T_MOD || t == T_ELEMENT || t == T_ATTACH)
                            {
                                var e = (XmlElement)doc.ReadNode(xr);
                                uint nm = ValueHash(Child(e, "Name")?.InnerText);
                                if (nm == 0) continue;
                                if (t == T_MOD) { if (slots.Contains(ValueHash(Child(e, "Slot")?.InnerText)) && !mods.ContainsKey(nm)) mods[nm] = e; }
                                else if (t == T_ELEMENT) { if (!elements.ContainsKey(nm)) elements[nm] = e; }
                                else if (!att.ContainsKey(nm)) att[nm] = e;
                                continue;
                            }
                            xr.Skip();
                            continue;
                        }
                        xr.Read();
                    }
                }
            }
            catch (Exception ex) { catErrors.Add(catalogue.Path + ": " + ex.Message); }
            catElements = elements; catAttach = att; catPaints = paints; catMods = mods;
        }
    }

    static float Float(XmlElement e) => Attr(e, "value");

    /// <summary>A value as text: hash_XXXXXXXX replaced by its name when strings_rpf9.txt has it.</summary>
    static string Text(string s)
    {
        s = (s ?? "").Trim();
        uint h = HashName(s);
        return h != 0 ? (Rpf9Strings.Get(h) ?? s) : s;
    }

    static float Attr(XmlElement e, string a)
    {
        var s = e?.GetAttribute(a);
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0f;
    }

    static byte[] Extract(Rpf9FileEntry fe, List<string> errors)
    {
        try { var d = fe.File.ExtractFile(fe); if (d == null) errors.Add("unable to extract " + fe.Path); return d; }
        catch (Exception ex) { errors.Add(fe.Path + ": " + ex.Message); return null; }
    }

    static XmlElement Parse(byte[] d, Rpf9FileEntry fe, List<string> errors)
    {
        try
        {
            var xml = Rpf9Psin.ToXml(d, fe);
            if (string.IsNullOrEmpty(xml)) return null;
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            return doc.DocumentElement;
        }
        catch (Exception ex) { errors.Add(fe.Path + ": " + ex.Message); return null; }
    }

    /// <summary>The records: the Items of the root's Data list (all Items one level under any root child).</summary>
    static IEnumerable<XmlElement> TopItems(XmlElement root)
    {
        foreach (XmlNode c in root.ChildNodes)
            if (c is XmlElement ce) foreach (var it in Items(ce)) yield return it;
    }

    static IEnumerable<XmlElement> Items(XmlNode n)
    {
        if (n == null) yield break;
        foreach (XmlNode c in n.ChildNodes) if (c is XmlElement e && e.Name == "Item") yield return e;
    }

    /// <summary>Child element by name, or by its hash_XXXXXXXX form (joaat as written, or lowercased).</summary>
    static XmlElement Child(XmlNode n, string name)
    {
        if (n == null) return null;
        uint h1 = Rpf9Psin.Joaat(name, false), h2 = Rpf9Psin.Joaat(name);
        foreach (XmlNode c in n.ChildNodes)
        {
            if (!(c is XmlElement e)) continue;
            if (e.Name == name) return e;
            uint h = HashName(e.Name);
            if (h != 0 && (h == h1 || h == h2)) return e;
        }
        return null;
    }

    static XmlElement ChildByHash(XmlNode n, uint hash)
    {
        if (n == null) return null;
        foreach (XmlNode c in n.ChildNodes)
            if (c is XmlElement e && (HashName(e.Name) == hash || Rpf9Psin.Joaat(e.Name, false) == hash)) return e;
        return null;
    }

    static uint HashName(string s)
    {
        if (s != null && s.Length == 13 && s.StartsWith("hash_", StringComparison.OrdinalIgnoreCase) &&
            uint.TryParse(s.Substring(5), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h)) return h;
        return 0;
    }

    /// <summary>joaat of a value: the hash a hash_XXXXXXXX stands for, else the lowercased name's.</summary>
    static uint ValueHash(string s)
    {
        s = (s ?? "").Trim();
        if (s.Length == 0) return 0;
        uint h = HashName(s);
        return h != 0 ? h : Rpf9Psin.Joaat(s);
    }

    static ulong Key(XmlNode n)
    {
        var s = n?.InnerText?.Trim() ?? "";
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
        return ulong.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    static int IndexOf(byte[] d, byte[] p)
    {
        if (p.Length == 0 || d.Length < p.Length) return -1;
        byte p0 = p[0];
        int last = d.Length - p.Length;
        for (int i = Array.IndexOf(d, p0, 0); i >= 0 && i <= last; i = Array.IndexOf(d, p0, i + 1))
        {
            int k = 1;
            while (k < p.Length && d[i + k] == p[k]) k++;
            if (k == p.Length) return i;
        }
        return -1;
    }
}
