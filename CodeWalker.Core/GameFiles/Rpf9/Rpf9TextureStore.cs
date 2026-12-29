using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeWalker.Utils;

namespace CodeWalker.GameFiles;

/// <summary>
/// Finds the textures of RPF9 drawables. Drawables carry no textures: each shader texture reference has a
/// 64-bit key into the TTDB packs (*.ttpf anywhere under the game folder). The packs give no names or sampler
/// slots, so each shader's diffuse and normal map are picked by format and colour (see <see cref="Apply"/>).
/// </summary>
public class Rpf9TextureStore : IDisposable
{
    readonly List<Rpf9Ttdb> packs = new List<Rpf9Ttdb>();
    readonly Dictionary<ulong, Rpf9Ttdb> byKey = new Dictionary<ulong, Rpf9Ttdb>();
    readonly Dictionary<ulong, Texture> full = new Dictionary<ulong, Texture>();
    readonly Dictionary<ulong, int> kind = new Dictionary<ulong, int>();   // see Kind
    public readonly List<string> Errors = new List<string>();
    public int KeyCount => byKey.Count;
    public int PackCount => packs.Count;

    public Rpf9TextureStore(string gameFolder)
    {
        var files = FindPacks(gameFolder, Errors).ToArray();
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            try
            {
                var p = new Rpf9Ttdb(f);
                packs.Add(p);
                foreach (var k in p.Index.Keys) if (!byKey.ContainsKey(k)) byKey[k] = p;
            }
            catch (Exception ex) { Errors.Add(Path.GetFileName(f) + ": " + ex.Message); }
        }
    }

    /// <summary>
    /// The *.ttpf packs of a game folder: <c>data\ttdb</c> and <c>pack\&lt;pack&gt;\data\ttdb</c> (the game's layout). A
    /// folder without that layout (e.g. a ttdb folder itself) is walked recursively, skipping folders that can't be
    /// read. A plain AllDirectories search fails as a whole on a drive root (System Volume Information is access
    /// denied), which left the store empty when the game folder was G:\.
    /// </summary>
    static List<string> FindPacks(string folder, List<string> errors)
    {
        var res = new List<string>();
        var roots = new List<string>();
        string baseTtdb = Path.Combine(folder, "data", "ttdb");
        if (Directory.Exists(baseTtdb)) roots.Add(baseTtdb);
        string packDir = Path.Combine(folder, "pack");
        if (Directory.Exists(packDir))
        {
            try
            {
                foreach (var p in Directory.GetDirectories(packDir))
                {
                    var t = Path.Combine(p, "data", "ttdb");
                    if (Directory.Exists(t)) roots.Add(t);
                }
            }
            catch (Exception ex) { errors.Add(packDir + ": " + ex.Message); }
        }
        if (roots.Count == 0) roots.Add(folder);
        var stack = new Stack<string>(roots);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            try { res.AddRange(Directory.GetFiles(d, "*.ttpf")); }
            catch (Exception ex) { errors.Add(d + ": " + ex.Message); continue; }
            try
            {
                foreach (var sub in Directory.GetDirectories(d))
                {
                    try { if ((File.GetAttributes(sub) & (FileAttributes.System | FileAttributes.Hidden)) != 0) continue; } catch { continue; }
                    stack.Push(sub);
                }
            }
            catch (Exception ex) { errors.Add(d + ": " + ex.Message); }
        }
        return res;
    }

    public void Dispose() { foreach (var p in packs) p.Dispose(); packs.Clear(); byKey.Clear(); dups.Clear(); }

    readonly Dictionary<ulong, ulong> dups = new Dictionary<ulong, ulong>();
    public int DuplicateCount => dups.Count;

    /// <summary>
    /// Adds a texture duplicates table (ttdb/globalduplicates.ztdup: textures.rpf and each pack have one; exe 0x141ACD830):
    /// "EDUP", u32 n, then n sorted {u64 duplicate key, u64 key of the stored texture}. Bytes after the pairs are not read
    /// by the game. Drawables reference the duplicate keys, the TTDB packs only store the canonical one.
    /// </summary>
    public int AddDuplicates(byte[] data)
    {
        if (data == null || data.Length < 8 || data[0] != 'E' || data[1] != 'D' || data[2] != 'U' || data[3] != 'P') return 0;
        int n = BitConverter.ToInt32(data, 4), added = 0;
        lock (this)
        {
            for (int i = 0; i < n && 8 + 16 * i + 16 <= data.Length; i++)
            {
                ulong k = BitConverter.ToUInt64(data, 8 + 16 * i), v = BitConverter.ToUInt64(data, 16 + 16 * i);
                if (!dups.ContainsKey(k)) { dups[k] = v; added++; }
            }
        }
        return added;
    }

    /// <summary>The key the packs store a texture under (follows the duplicates tables).</summary>
    public ulong Resolve(ulong key)
    {
        for (int i = 0; i < 4 && !byKey.ContainsKey(key) && dups.TryGetValue(key, out var v); i++) key = v;
        return key;
    }

    public bool Has(ulong key) => key != 0 && byKey.ContainsKey(Resolve(key));

    /// <summary>The TTDB record (size, format, mips) of a key, or null if missing.</summary>
    public Rpf9Ttdb.Record Record(ulong key)
    {
        lock (this) { key = Resolve(key); return byKey.TryGetValue(key, out var p) ? p.RecordOf(key) : null; }
    }

    /// <summary>Full texture for a key (cached), or null if missing or undecodable.</summary>
    public Texture Get(ulong key)
    {
        lock (this)
        {
            key = Resolve(key);
            if (full.TryGetValue(key, out var t)) return t;
            if (!byKey.TryGetValue(key, out var p)) return null;
            try { t = p.GetTexture(key); }
            catch (Exception ex) { Errors.Add(key.ToString("x16") + ": " + ex.Message); t = null; }
            full[key] = t;
            return t;
        }
    }

    /// <summary>0 other, 1 colour (sRGB), 2 normal map, 3 placeholder (tiny constant texture), 4 array / cube map, -1 missing.</summary>
    public int Kind(ulong key)
    {
        lock (this)
        {
            key = Resolve(key);
            if (kind.TryGetValue(key, out int k)) return k;
            k = -1;
            if (byKey.TryGetValue(key, out var p))
            {
                var r = p.GetRecord(p.Index[key]);
                if (r.W <= 16 && r.H <= 16) k = 3;
                else if (r.Slices > 1 || r.Cube || r.Dim != 1) k = 4;   // arrays (e.g. vehicle paint palettes), cube maps
                else if (Rpf9Texture.IsSrgb(r.Fmt)) k = 1;
                else if (r.Fmt == 83 || r.Fmt == 84) k = 2;   // BC5: two-channel normal map
                else k = LooksLikeNormal(p, key, r) ? 2 : 0;
            }
            kind[key] = k;
            return k;
        }
    }

    static readonly Dictionary<int, uint> extraNames = new Dictionary<int, uint>();
    static readonly HashSet<uint> extraHashes = new HashSet<uint>();

    /// <summary>Parameter name for a texture slot with no known sampler: joaat("rpf9_tex" + slot), registered in JenkIndex.</summary>
    public static uint ExtraSlotName(int slot)
    {
        lock (extraNames)
        {
            if (extraNames.TryGetValue(slot, out var h)) return h;
            var s = "rpf9_tex" + slot;
            h = JenkHash.GenHash(s);
            JenkIndex.Ensure(s, h);
            extraNames[slot] = h;
            extraHashes.Add(h);
            return h;
        }
    }

    /// <summary>True for <see cref="ExtraSlotName"/> names: textures listed for inspection that must not be drawn as the diffuse.</summary>
    public static bool IsExtraSlotName(uint h) { lock (extraNames) return extraHashes.Contains(h); }

    static bool IsWeaponShader(uint h) => h == 0xe68a4a98 /* weapon */ || h == 0x348b6795 /* weapon_muv_alpha */;

    /// <summary>
    /// Paint palette row shown for vehicle paint. In the game the row and slice are the vehicle's colour indices
    /// (per-instance material record bytes); CodeWalker has no instance,
    /// so one fixed row is used. 68 = white.
    /// </summary>
    public static int PaintRow = 68;
    /// <summary>x in the palette row (the shader takes it from a mask channel); 0.75 is the row's plain colour.</summary>
    public static float PaintX = 0.75f;

    /// <summary>Vehicle paint palette: 128x256 RGBA8 2D array (8 slices of 256 colour ramps).</summary>
    public bool IsPaintPalette(ulong key)
    {
        if (key == 0) return false;
        lock (this)
        {
            key = Resolve(key);
            if (!byKey.TryGetValue(key, out var p)) return false;
            var r = p.GetRecord(p.Index[key]);
            return r.W == 128 && r.H == 256 && r.Slices > 1 && r.Dim == 1 && !r.Cube && (r.Fmt == 28 || r.Fmt == 29);
        }
    }

    /// <summary>
    /// Palette entry (slice 0 row, x) per vehicle shader whose part is not body paint. The game fills every part's
    /// paint record at runtime; these stand-ins come from the palette's own ramps (row 96 = neutral dark grey,
    /// row 112 = neutral silver). Shaders not listed get <see cref="PaintRow"/> / <see cref="PaintX"/>.
    /// </summary>
    public static readonly Dictionary<uint, (int Row, float X)> PaintRoles = new Dictionary<uint, (int, float)>
    {
        { 0x99ad6fc9, (96, 0.04f) },   // tyres (vehicles_wheels tyre_*): dark rubber
        { 0xc5cdbdd2, (112, 0.75f) },  // rims (vehicles_wheels rim_*): silver
        { 0xf3ad0561, (112, 0.35f) },  // brake discs and calipers: dark metal
        { 0x03b27476, (96, 0.0f) },    // vehicle glass: dark tint
    };

    readonly Dictionary<(ulong, int, float), Texture> paint = new Dictionary<(ulong, int, float), Texture>();

    /// <summary>A flat 4x4 texture of palette slice 0 at (row, x) (cached).</summary>
    Texture PaintColour(ulong key, int prow, float px0)
    {
        lock (this)
        {
            if (paint.TryGetValue((key, prow, px0), out var t)) return t;
            t = null;
            var pt = Get(key);   // slice 0
            byte[] px = null;
            try { px = pt != null ? DDSIO.GetPixels(pt, 0) : null; } catch (Exception ex) { Errors.Add(key.ToString("x16") + ": " + ex.Message); }
            if (px != null && px.Length >= pt.Width * pt.Height * 4)
            {
                int row = Math.Max(0, Math.Min(pt.Height - 1, prow));
                int x = Math.Max(0, Math.Min(pt.Width - 1, (int)(px0 * pt.Width)));
                int o = 4 * (row * pt.Width + x);   // BGRA
                var chain = new List<byte[]>();
                for (int s = 4; s >= 1; s /= 2)
                {
                    var m = new byte[s * s * 4];
                    for (int i = 0; i < s * s; i++) { m[4 * i] = px[o]; m[4 * i + 1] = px[o + 1]; m[4 * i + 2] = px[o + 2]; m[4 * i + 3] = 255; }
                    chain.Add(m);
                }
                t = Rpf9Texture.MakeTexture(key.ToString("x16") + "_paint" + row + "_" + x, 4, 4, 91, chain); // 91 = B8G8R8A8_UNORM_SRGB
            }
            paint[(key, prow, px0)] = t;
            return t;
        }
    }

    readonly Dictionary<ulong, Texture> grey = new Dictionary<ulong, Texture>();

    /// <summary>The green channel of a texture as an opaque grey BGRA8 texture with a box-filtered mip chain (cached).</summary>
    Texture GreyFromGreen(ulong key)
    {
        lock (this)
        {
            if (grey.TryGetValue(key, out var g)) return g;
            g = null;
            var t = Get(key);
            byte[] px = null;
            try { px = t != null ? DDSIO.GetPixels(t, 0) : null; } catch (Exception ex) { Errors.Add(key.ToString("x16") + ": " + ex.Message); }
            if (px != null && px.Length >= t.Width * t.Height * 4)
            {
                int w = t.Width, h = t.Height;
                var lum = new byte[w * h];
                for (int i = 0; i < lum.Length; i++) lum[i] = px[4 * i + 1];
                var chain = new List<byte[]>();
                while (true)
                {
                    var m = new byte[w * h * 4];
                    for (int i = 0; i < w * h; i++) { m[4 * i] = m[4 * i + 1] = m[4 * i + 2] = lum[i]; m[4 * i + 3] = 255; }
                    chain.Add(m);
                    if (w == 1 && h == 1) break;
                    int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                    var nl = new byte[nw * nh];
                    for (int y = 0; y < nh; y++)
                        for (int x = 0; x < nw; x++)
                        {
                            int x0 = Math.Min(2 * x, w - 1), x1 = Math.Min(2 * x + 1, w - 1), y0 = Math.Min(2 * y, h - 1), y1 = Math.Min(2 * y + 1, h - 1);
                            nl[y * nw + x] = (byte)((lum[y0 * w + x0] + lum[y0 * w + x1] + lum[y1 * w + x0] + lum[y1 * w + x1] + 2) / 4);
                        }
                    lum = nl; w = nw; h = nh;
                }
                g = Rpf9Texture.MakeTexture(key.ToString("x16") + "_grey", t.Width, t.Height, 87, chain); // 87 = B8G8R8A8_UNORM
            }
            grey[key] = g;
            return g;
        }
    }

    static uint liverySlotName;
    /// <summary>Parameter name of a vehicle livery overlay ("rpf9_livery"): the renderer samples it at texcoord1 (= uv2,
    /// vertex slot 14) and only inside [0,1], like the game's LiveryOn shader.</summary>
    public static uint LiverySlotName
    {
        get
        {
            if (liverySlotName == 0) { liverySlotName = JenkHash.GenHash("rpf9_livery"); JenkIndex.Ensure("rpf9_livery", liverySlotName); }
            return liverySlotName;
        }
    }

    /// <summary>Shaders that got the livery in the last <see cref="Apply"/>.</summary>
    public int LiveryShaders { get; private set; }

    readonly Dictionary<string, Texture> liveries = new Dictionary<string, Texture>();
    readonly Dictionary<string, string> liveryInfos = new Dictionary<string, string>();

    /// <summary>What the last <see cref="Apply"/> decoded from the livery atlas (slots used, missing paints), or "".</summary>
    public string LiveryInfo { get; private set; } = "";

    /// <summary>
    /// A livery atlas turned into paint colours (cached). Per texel (stored bytes):
    ///   slot  = B / 16 (B is 8 + 16 * slot; B below 4 = no livery),
    ///   colour = stops[0..2][slot] along G: c0 at G &lt;= 16, c1 at 128, c2 at G &gt;= 240, linear in between,
    ///   alpha = R / 128 (clamped; 128 inside the art, falling to 0 over its anti-aliased edge).
    /// stops: the DATA record's three paint lists as colours (0xAABBGGRR, 0 = paint not found -> transparent).
    /// Slot = B and stop = G are read from the data (every slot's texels only reach the stops its lists fill); the stop
    /// positions 16/128/240 and alpha = R/128 are where the art's values sit, not code from the game.
    /// </summary>
    Texture LiveryOverlay(ulong key, uint[][] stops)
    {
        if (stops == null || stops.Length < 3 || stops.Any(s => s == null)) return null;
        string ck = key.ToString("x16") + ":" + string.Join("|", stops.Select(s => string.Join(",", s)));
        lock (this)
        {
            if (liveries.TryGetValue(ck, out var lt)) { LiveryInfo = liveryInfos.TryGetValue(ck, out var li0) ? li0 : ""; return lt; }
            lt = null;
            var t = Get(key);
            byte[] px = null;
            try { px = t != null ? DDSIO.GetPixels(t, 0) : null; } catch (Exception ex) { Errors.Add(key.ToString("x16") + ": " + ex.Message); }
            string info = t == null ? "atlas texture not in the TTDB packs" : "";
            if (px != null && px.Length >= t.Width * t.Height * 4)
            {
                int w = t.Width, h = t.Height;
                var cur = new byte[w * h * 4];
                var slotTexels = new SortedDictionary<int, int>();
                var missing = new SortedSet<string>();
                for (int i = 0; i < w * h; i++)
                {
                    int b = px[4 * i], g = px[4 * i + 1], r = px[4 * i + 2];
                    if (b < 4) continue;   // background: transparent black
                    int slot = b / 16;
                    int a = Math.Min(255, r * 255 / 128);
                    int s0, s1; float f;
                    if (g <= 128) { s0 = 0; s1 = 1; f = (g - 16) / 112f; } else { s0 = 1; s1 = 2; f = (g - 128) / 112f; }
                    f = Math.Max(0f, Math.Min(1f, f));
                    uint ca = slot < stops[s0].Length ? stops[s0][slot] : 0, cb = slot < stops[s1].Length ? stops[s1][slot] : 0;
                    if (f <= 0f) cb = ca; else if (f >= 1f) ca = cb;
                    if (a > 0) slotTexels[slot] = slotTexels.TryGetValue(slot, out var n) ? n + 1 : 1;
                    if (ca == 0 || cb == 0)
                    {
                        if (a > 0) missing.Add(slot + "/" + (ca == 0 ? s0 : s1));
                        continue;
                    }
                    float Mix(int sh) => ((ca >> sh) & 255) + (((cb >> sh) & 255) - (float)((ca >> sh) & 255)) * f;
                    cur[4 * i] = (byte)(Mix(16) + 0.5f);       // B
                    cur[4 * i + 1] = (byte)(Mix(8) + 0.5f);    // G
                    cur[4 * i + 2] = (byte)(Mix(0) + 0.5f);    // R
                    cur[4 * i + 3] = (byte)a;
                }
                // texel counts per slot: a slot with a handful of texels is block-compression bleed at shape edges, not art
                info = "slots drawn (texels) " + (slotTexels.Count > 0 ? string.Join(", ", slotTexels.Select(kv => kv.Key + ":" + kv.Value)) : "none")
                    + (missing.Count > 0 ? "; slot/stop with no paint colour (left transparent): " + string.Join(", ", missing) : "");
                var chain = new List<byte[]> { cur };
                while (w > 1 || h > 1)
                {
                    int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                    var m = new byte[nw * nh * 4];
                    for (int y = 0; y < nh; y++)
                        for (int x = 0; x < nw; x++)
                        {
                            int x0 = Math.Min(2 * x, w - 1), x1 = Math.Min(2 * x + 1, w - 1), y0 = Math.Min(2 * y, h - 1), y1 = Math.Min(2 * y + 1, h - 1);
                            for (int c = 0; c < 4; c++)
                                m[4 * (y * nw + x) + c] = (byte)((cur[4 * (y0 * w + x0) + c] + cur[4 * (y0 * w + x1) + c] + cur[4 * (y1 * w + x0) + c] + cur[4 * (y1 * w + x1) + c] + 2) / 4);
                        }
                    chain.Add(m);
                    cur = m; w = nw; h = nh;
                }
                // paint colours are sRGB bytes, like the paint palettes (PaintColour)
                lt = Rpf9Texture.MakeTexture(key.ToString("x16") + "_livery", t.Width, t.Height, 91, chain); // B8G8R8A8_UNORM_SRGB
            }
            liveries[ck] = lt;
            liveryInfos[ck] = info;
            LiveryInfo = info;
            return lt;
        }
    }

    /// <summary>average of a small mip is the flat-normal blue (0.5, 0.5, 1)</summary>
    bool LooksLikeNormal(Rpf9Ttdb p, ulong key, Rpf9Ttdb.Record r)
    {
        try
        {
            var small = p.GetTextureMip(key, 32);
            if (small == null) return false;
            var px = DDSIO.GetPixels(small, 0);   // BGRA
            if (px == null || px.Length < 4) return false;
            double b = 0, g = 0, rr = 0; int n = px.Length / 4;
            for (int i = 0; i < n; i++) { b += px[4 * i]; g += px[4 * i + 1]; rr += px[4 * i + 2]; }
            b /= n; g /= n; rr /= n;
            return Math.Abs(rr - 128) < 40 && Math.Abs(g - 128) < 40 && b > 200;
        }
        catch (Exception) { return false; }
    }

    /// <summary>
    /// Gives each shader of the drawables a DiffuseSampler (lowest-slot sRGB texture) and a BumpSampler (lowest-slot
    /// normal map) so CodeWalker's basic shader can draw them. Returns the number of shaders that got a diffuse map.
    /// liveryKey / liveryStops: a vehicle livery atlas and its DATA record's paint colours (Rpf9VehicleLivery.Livery
    /// Texture / Stops), decoded to colours and laid over every vehicle paint shader (one with a paint palette); see
    /// <see cref="LiveryOverlay"/>. No stops = no livery drawn.
    /// </summary>
    public int Apply(List<Rpf9Drawable.Item> items, ulong liveryKey = 0, uint[][] liveryStops = null)
    {
        int textured = 0;
        LiveryShaders = 0;
        LiveryInfo = "";
        var livery = liveryKey != 0 ? LiveryOverlay(liveryKey, liveryStops) : null;
        if (liveryKey != 0 && liveryStops == null) LiveryInfo = "no paint lists for this livery";
        foreach (var it in items)
        {
            var shaders = it.Drawable?.ShaderGroup?.Shaders?.DataItems;
            if (shaders == null) continue;
            var byShader = new Dictionary<int, List<Rpf9Drawable.TexRef>>();
            foreach (var tr in it.TexRefs)
            {
                if (!byShader.TryGetValue(tr.Shader, out var l)) byShader[tr.Shader] = l = new List<Rpf9Drawable.TexRef>();
                l.Add(tr);
            }
            var used = new List<Texture>();
            foreach (var kv in byShader)
            {
                if (kv.Key < 0 || kv.Key >= shaders.Length) continue;
                ulong diff = 0, bump = 0;
                kv.Value.Sort((a, b) => a.Slot.CompareTo(b.Slot));
                foreach (var tr in kv.Value)
                {
                    int k = Kind(tr.Key);
                    if (k == 1 && diff == 0) diff = tr.Key;
                    else if (k == 2 && bump == 0) bump = tr.Key;
                }
                var sh = shaders[kv.Key];
                var pars = new List<ShaderParameter>();
                var names = new List<MetaName>();
                void AddTex(Texture t, ShaderParamNames name)
                {
                    if (t == null) return;
                    pars.Add(new ShaderParameter { DataType = 0, Data = t });
                    names.Add((MetaName)(uint)name);
                    if (!used.Contains(t)) used.Add(t);
                }
                ulong pal = 0;
                foreach (var tr in kv.Value) if (pal == 0 && IsPaintPalette(tr.Key)) pal = tr.Key;
                if (diff != 0) AddTex(Get(diff), ShaderParamNames.DiffuseSampler);
                else if (pal != 0)
                {
                    var role = PaintRoles.TryGetValue((uint)sh.Name, out var pr) ? pr : (PaintRow, PaintX);
                    AddTex(PaintColour(pal, role.Item1, role.Item2), ShaderParamNames.DiffuseSampler);
                }
                else if (IsWeaponShader((uint)sh.Name))
                {
                    // weapon shader: slot 0 is a packed, tintable base (G = grey albedo, B = tint mask); the
                    // colour comes from a tint palette we don't have, so show the grey albedo
                    foreach (var tr in kv.Value)
                        if (Kind(tr.Key) == 0) { AddTex(GreyFromGreen(tr.Key), ShaderParamNames.DiffuseSampler); break; }
                }
                // tintable ped shaders (_muv) get no diffuse on purpose: their slot 0 is a palette index map and the
                // palettes are picked per ped at runtime (not in the files)
                if (bump != 0) AddTex(Get(bump), ShaderParamNames.BumpSampler);
                // the livery is sampled at uv2: only shaders with a mesh that has one can show it (wheels have none)
                if (livery != null && pal != 0 && it.Uv2Shaders.Contains(kv.Key)) { AddTex(livery, (ShaderParamNames)LiverySlotName); LiveryShaders++; }
                // every other texture of the shader as "rpf9_tex<slot>" (Materials tab only; the renderer ignores these names)
                var done = new HashSet<ulong> { Resolve(diff), Resolve(bump) };
                foreach (var tr in kv.Value)
                {
                    if (tr.Key == 0 || !done.Add(Resolve(tr.Key))) continue;
                    var t = Get(tr.Key);
                    if (t == null) continue;
                    var nm = tr.Hash != 0 ? Rpf9Strings.Get(tr.Hash) : null;
                    if (nm != null && t.Name == Resolve(tr.Key).ToString("x16")) t.Name = nm;
                    AddTex(t, (ShaderParamNames)ExtraSlotName(tr.Slot));
                }
                if (pars.Count == 0) continue;
                if (names.Contains((MetaName)(uint)ShaderParamNames.DiffuseSampler)) textured++;
                sh.ParametersList = new ShaderParametersBlock { Parameters = pars.ToArray(), Hashes = names.ToArray(), Owner = sh };
            }
            if (used.Count > 0)
            {
                var td = new TextureDictionary();
                td.BuildFromTextureList(used);
                it.Drawable.ShaderGroup.TextureDictionary = td;
            }
        }
        return textured;
    }
}
