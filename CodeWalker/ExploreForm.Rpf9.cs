using CodeWalker.Forms;
using CodeWalker.GameFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodeWalker
{
    //viewing the files of RPF9 archives
    public partial class ExploreForm
    {
        private void InitRpf9()
        {
            InitRpf9FileTypes();

            //the keys come from the user's own game, and there's no file cache as that only knows GTA V
            var src = GTAFolder.FindRpf9Keys();
            if (src == null)
            {
                using var ofd = new OpenFileDialog();
                ofd.Title = "RPF9 keys: select the game exe (game_scarlett_master.exe, PS5: decrypted eboot.bin) or a key file (rpf9_keys.dat)";
                ofd.Filter = "Game exe or key file (*.exe;*.bin;*.dat)|*.exe;*.bin;*.dat|All files (*.*)|*.*";
                if (ofd.ShowDialog(this) != DialogResult.OK)
                {
                    UpdateStatus("RPF9: no keys selected.");
                    return;
                }
                src = ofd.FileName;
                GTAFolder.SetRpf9Keys(src);
            }
            Task.Run(async () =>
            {
                try
                {
                    UpdateStatus("Loading RPF9 keys from " + src + "...");
                    if (GTAFolder.IsRpf9KeyFile(src)) Rpf9Keys.LoadKeyFile(src, null);
                    else Rpf9Keys.Load(src, null);
                }
                catch (Exception ex)
                {
                    UpdateStatus("Unable to load RPF9 keys from " + src + ": " + ex.Message);
                    return;
                }

                try
                {
                    await RefreshMainTreeViewAsync();
                }
                catch (Exception ex)
                {
                    UpdateStatus("Scan failed: " + ex.Message);
                    return;
                }

                UpdateStatus((Rpf9Strings.FindFile() != null) ? "Scan complete." : "Scan complete. Files are shown by their hash, because there's no " + Rpf9Strings.FileName + " next to CodeWalker or in %LocalAppData%\\CodeWalker.");
            });
        }

        private static void InitRpf9FileTypes()
        {
            //RPF9 extensions, from the exe's extension id tables. GTA V viewers don't understand these formats.
            InitFileType(".mrf", "Move Network File (RPF9)", 18);
            InitFileType(".cut", "Cutscene (RPF9)", 12);
            InitFileType(".gfx", "Scaleform Flash", 7);
            InitFileType(".zmf", "Manifest", 14);
            InitFileType(".zdr", "Drawable", 11, FileTypeAction.ViewModel);
            InitFileType(".zft", "Fragment", 11, FileTypeAction.ViewModel);
            InitFileType(".zbn", "Collisions", 19, FileTypeAction.ViewModel);
            InitFileType(".znv", "Navmesh", 9, FileTypeAction.ViewModel);
            InitFileType(".zdd", "Drawable Dictionary", 12, FileTypeAction.ViewModel);
            InitFileType(".ztd", "Texture Dictionary", 16, FileTypeAction.ViewYtd);
            InitFileType(".ttpf", "Texture Pack (TTDB)", 16, FileTypeAction.ViewYtd);
            InitFileType(".zbd", "Bounds Dictionary", 19);
            InitFileType(".zpd", "Physics Dictionary", 19);
            InitFileType(".zbs", "Blend Shapes", 9);
            InitFileType(".zsd", "Shader Data", 9);
            InitFileType(".zmt", "Metadata (PSIN / PRD0)", 6, FileTypeAction.ViewXml, true);
            InitFileType(".zsc", "Script", 13);
            InitFileType(".zcs", "Compiled Shaders", 9);
            InitFileType(".zdatb", "Data", 9);
            InitFileType(".zbdr", "Drawable (ZBDR)", 11);
            InitFileType(".zbdd", "Drawable Dictionary (ZBDD)", 12);
            InitFileType(".zbft", "Fragment (ZBFT)", 11);
            InitFileType(".zvert", "Vertex Data", 9);
            InitFileType(".zcd", "Clip Dictionary", 18, FileTypeAction.ViewYcd);
            InitFileType(".zld", "Cloth Dictionary", 9);
            InitFileType(".zpmd", "Parameterized Motion Dictionary", 18);
            InitFileType(".zpm", "Parameterized Motion", 18);
            InitFileType(".zed", "Expression Dictionary", 9);
            InitFileType(".zpt", "Particle Effect", 18);
            InitFileType(".zmap", "Map Data (PRD0)", 21, FileTypeAction.ViewXml, true);
            InitFileType(".ztyp", "Archetype Definitions (PRD0)", 20, FileTypeAction.ViewXml, true);
            InitFileType(".zch", "Clip Hierarchy", 18);
            InitFileType(".zldb", "Level Database", 9);
            InitFileType(".zjd", "Joint Data", 9);
            InitFileType(".zad", "Animation Data", 18);
            InitFileType(".znvs", "Nav Mesh Set", 9);
            InitFileType(".zpl", "Point List", 9);
            InitFileType(".znd", "Path Nodes", 8);
            InitFileType(".zvr", "Vehicle Record", 9);
            InitFileType(".zwr", "Waypoint Record", 9);
            InitFileType(".znh", "Nav Hierarchy", 9);
            InitFileType(".zfd", "Frame Filter Dictionary", 9);
            InitFileType(".zas", "Anim Scene (PRD0)", 20, FileTypeAction.ViewXml, true);
            InitFileType(".zsm", "Secondary Motion", 9, FileTypeAction.ViewText);
            InitFileType(".zscript", "Script", 13);
            InitFileType(".zascript", "Script", 13);
            InitFileType(".zsma", "ZSMA", 9);
            InitFileType(".iasf", "IASF", 9);
            InitFileType(".zfc", "Metadata (PSIN, ZFC)", 6, FileTypeAction.ViewXml, true);
            InitFileType(".zlfc", "Metadata (PSIN, ZLFC)", 6, FileTypeAction.ViewXml, true);
            InitFileType(".zcg", "ZCG", 9);
            InitFileType(".zasd", "ZASD", 9);
            InitFileType(".rdb", "RDB", 9);
            InitFileType(".zfbs", "ZFBS", 9);
            InitFileType(".zcps", "ZCPS", 9);
            InitFileType(".zsp", "ZSP", 9);
            InitFileType(".ztsl", "ZTSL", 9);
            InitFileType(".zmmd", "ZMMD", 9);
            InitFileType(".zfid", "Face Morph Data", 9);
            InitFileType(".zmsk", "Mask", 9);
            InitFileType(".zhdat", "ZHDAT", 9);
            InitFileType(".znmd", "ZNMD", 9);
            InitFileType(".zsmm", "ZSMM", 9);
            InitFileType(".zascd", "Anim Scene Dictionary (PRD0)", 20, FileTypeAction.ViewXml, true);
            InitFileType(".zrd", "ZRD", 9);
            InitFileType(".zsmam", "Secondary Motion Asset Map", 9, FileTypeAction.ViewText);
            InitFileType(".zldbmt", "Level Database Metadata (PRD0)", 20, FileTypeAction.ViewXml, true);
            InitFileType(".zkit", "Kit (PRD0)", 20, FileTypeAction.ViewXml, true);
            InitFileType(".zcgc", "ZCGC", 9);
            InitFileType(".zcov", "Cover Regions (PRD0)", 20, FileTypeAction.ViewXml, true);
            InitFileType(".bin", "File", 4);
        }

        /// <summary>true for text XML (optional UTF-8 BOM and leading whitespace, then '&lt;'), as opposed to binary metadata</summary>
        private static bool IsTextXml(byte[] data)
        {
            if (data == null) return false;
            int i = (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) ? 3 : 0;
            while (i < data.Length && (data[i] == ' ' || data[i] == '\t' || data[i] == '\r' || data[i] == '\n')) i++;
            return i < data.Length && data[i] == '<';
        }
        /// <summary>true when the first 4 KB are UTF-8 text: no control bytes other than tab / CR / LF, and no NULs</summary>
        private static bool IsPlainText(byte[] data)
        {
            if ((data == null) || (data.Length == 0)) return false;
            int n = Math.Min(data.Length, 4096);
            for (int i = 0; i < n; i++)
            {
                byte b = data[i];
                if ((b < 0x20) && (b != 9) && (b != 10) && (b != 13)) return false;
                if (b == 0x7F) return false;
            }
            return true;
        }
        /// <summary>RPF9 PSIN / PRD0 metadata (any extension) -> decoded XML in the XML viewer. false if it isn't metadata.</summary>
        private bool ViewRpf9Meta(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            if (!Rpf9Psin.IsMetadata(data, e)) return false;
            string xml;
            try
            {
                Cursor = Cursors.WaitCursor;
                xml = Rpf9Psin.ToXml(data, e);
            }
            catch (Exception ex)
            {
                UpdateStatus(name + ": metadata decode failed (" + ex.GetType().Name + ": " + ex.Message + "), showing hex");
                return false;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            if (xml == null) return false;
            XmlForm f = new XmlForm(this);
            f.Show();
            f.LoadXml(name + ".xml", path + ".xml", xml, null); //no RPF entry: saving goes to a file, never back into the archive
            return true;
        }

        private void ViewTtdb(string path)
        {
            var name = Path.GetFileName(path);
            Rpf9Ttdb pack;
            try { pack = new Rpf9Ttdb(path); }
            catch (Exception ex) { MessageBox.Show("Unable to open texture pack: " + ex.Message, name); return; }
            var list = new List<Texture>();
            foreach (var k in pack.Index.Keys) list.Add(pack.Placeholder(k));
            var td = new TextureDictionary();
            td.BuildFromTextureList(list);
            var f = new YtdForm(this);
            f.TextureLoader = t => pack.Load(t);
            f.FormClosed += (s, a) => pack.Dispose();
            f.Show();
            f.LoadYtd(new YtdFile { Name = name, TextureDict = td });
            UpdateStatus(name + ": " + list.Count + " textures (named by TTDB key; decoded when selected)");
        }

        private void ViewRpf9Ytd(string name, string path, byte[] data, Rpf9FileEntry e9)
        {
            //RPF9 texture dictionary
            var notes = new List<string>();
            var td = Rpf9Texture.ReadDictionary(data, e9.VirtualSize, notes);
            if (td == null)
            {
                MessageBox.Show("Not a texture dictionary this version understands.", name);
                ViewHex(name, path, data);
                return;
            }
            if ((td.Textures?.DataItems?.Length ?? 0) == 0)
            {
                if (notes.Count > 0)
                    MessageBox.Show("None of this dictionary's textures can be shown yet:\n" + string.Join("\n", notes.Take(10)), name);
                else
                    MessageBox.Show("This texture dictionary is empty: the header is valid but it holds 0 textures. The game ships it this way.", name);
                return;
            }
            var ytd9 = new YtdFile { Name = name, RpfFileEntry = e9, TextureDict = td };
            YtdForm f9 = new YtdForm(this);
            f9.Show();
            f9.LoadYtd(ytd9);
            if (notes.Count > 0) UpdateStatus(name + ": " + notes.Count + " texture(s) skipped: " + string.Join("; ", notes.Take(5)));
            return;
        }

        /// <summary>Everything that was read from the archives, before they're scanned again.</summary>
        private void ResetRpf9()
        {
            rpf9Textures?.Dispose();
            rpf9Textures = null;
            rpf9TextureDupsLoaded = false;
            rpf9Index = null;
            rpf9ClipCache.Clear();
            rpf9VehicleRecipes = null;
            rpf9VehicleRecipesPath = rpf9VehicleRecipesError = null;
            rpf9Liveries = null;
            rpf9Rigs.Clear();
            rpf9BoneDonor.Clear();
            rpf9BoneNoDonor.Clear();
            rpf9BoneScanned.Clear();
        }

        private Rpf9TextureStore rpf9Textures;
        private bool rpf9TextureDupsLoaded;
        /// <summary>RPF9 streamed textures: every *.ttpf under the game folder (opened on first use).</summary>
        private Rpf9TextureStore Rpf9Textures
        {
            get
            {
                if (rpf9Textures == null)
                {
                    var folder = GTAFolder.GetCurrentGTAFolderWithTrailingSlash();
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
                    rpf9Textures = new Rpf9TextureStore(folder);
                }
                if (!rpf9TextureDupsLoaded && AllRpfs != null)
                {
                    // drawables reference duplicate keys that the packs store under another key
                    rpf9TextureDupsLoaded = true;
                    foreach (var fe in Rpf9Index.TextureDuplicates)
                    {
                        try { rpf9Textures.AddDuplicates(fe.File.ExtractFile(fe)); }
                        catch (Exception ex) { rpf9Textures.Errors.Add(fe.Path + ": " + ex.Message); }
                    }
                }
                return rpf9Textures;
            }
        }

        /// <summary>RPF9 entries the viewers look up by name: clip dictionaries, secondary motion and its asset maps, drawables.</summary>
        private class Rpf9EntryIndex
        {
            public readonly Dictionary<string, Rpf9FileEntry> ClipDicts = new Dictionary<string, Rpf9FileEntry>(); // *.zcd by lowercase name without extension
            public readonly Dictionary<ulong, Rpf9FileEntry> ByHash = new Dictionary<ulong, Rpf9FileEntry>();      // .zsm/.zdr/.zdd/.zft by RPF9 name hash
            public readonly List<Rpf9FileEntry> AssetMaps = new List<Rpf9FileEntry>();                              // *.zsmam
            public readonly List<Rpf9FileEntry> TextureDuplicates = new List<Rpf9FileEntry>();                      // ttdb/globalduplicates.ztdup (textures.rpf + each pack)
            public readonly List<Rpf9FileEntry> VehicleMetadata = new List<Rpf9FileEntry>();                        // *.zmt in vehicle_metadata.rpf (brand recipes, livery data)
            public readonly Dictionary<string, Rpf9FileEntry> Fragments = new Dictionary<string, Rpf9FileEntry>(); // *.zft by lowercase name without extension (character rigs)
            public readonly Dictionary<uint, Rpf9FileEntry> FragmentsByJoaat = new Dictionary<uint, Rpf9FileEntry>(); // *.zft by joaat(lowercase name without extension) (kit "fragment" tags)
            public Dictionary<ulong, ulong[]> SecMotion;          // drawable name hash -> .zsm name hashes (all asset maps merged)
            public Dictionary<ulong, List<ulong>> SecMotionUsers; // .zsm name hash -> drawable name hashes
            public List<string> SecMotionErrors = new List<string>();
        }
        private Rpf9EntryIndex rpf9Index;
        private Rpf9EntryIndex Rpf9Index
        {
            get
            {
                if (rpf9Index != null) return rpf9Index;
                var res = new Rpf9EntryIndex();
                var rpfs = AllRpfs;
                if (rpfs == null) return res; // not loaded yet, try again next time
                var seen = new HashSet<RpfFile>();
                var stack = new Stack<RpfFile>(rpfs);
                while (stack.Count > 0)
                {
                    var rpf = stack.Pop();
                    if (rpf == null || !seen.Add(rpf)) continue;
                    if (rpf.Children != null) foreach (var c in rpf.Children) stack.Push(c);
                    if (rpf.AllEntries == null) continue;
                    foreach (var fe in rpf.AllEntries.OfType<Rpf9FileEntry>())
                    {
                        var nl = fe.NameLower;
                        if (nl.EndsWith(".zcd"))
                        {
                            var key = nl.Substring(0, nl.Length - 4);
                            if (!res.ClipDicts.ContainsKey(key)) res.ClipDicts[key] = fe;
                        }
                        else if (nl.EndsWith(".zsmam")) res.AssetMaps.Add(fe);
                        else if (nl.EndsWith(".ztdup")) res.TextureDuplicates.Add(fe);
                        else if (nl.EndsWith(".zmt") && (fe.Path ?? "").IndexOf("vehicle_metadata.rpf", StringComparison.OrdinalIgnoreCase) >= 0) res.VehicleMetadata.Add(fe);
                        else if (nl.EndsWith(".zsm") || nl.EndsWith(".zdr") || nl.EndsWith(".zdd") || nl.EndsWith(".zft"))
                        {
                            if (fe.NameHash64 != 0 && !res.ByHash.ContainsKey(fe.NameHash64)) res.ByHash[fe.NameHash64] = fe;
                            if (nl.EndsWith(".zft"))
                            {
                                var key = nl.Substring(0, nl.Length - 4);
                                if (!res.Fragments.ContainsKey(key)) res.Fragments[key] = fe;
                                var jh = Rpf9Psin.Joaat(key);
                                if (!res.FragmentsByJoaat.ContainsKey(jh)) res.FragmentsByJoaat[jh] = fe;
                            }
                        }
                    }
                }
                rpf9Index = res;
                return res;
            }
        }
        /// <summary>
        /// RPF9 vehicle paint recipes: common.rpf\data\vehicles\compressedrecipetints.meta (CPaletteIndexedRecipeTintsArray).
        /// Vehicle drawables carry no paint colours (their paint shaders read per-instance palette rows); the game takes them
        /// from these recipe tints: one entry per vehicleName + secondary recipes (brands such as AMBULANCE_BRAND_VCPARAMEDIC).
        /// Read on first use: lowercase vehicle name -> secondary recipe lists, plus the file path.
        /// </summary>
        private Dictionary<string, List<string>> rpf9VehicleRecipes;
        private string rpf9VehicleRecipesPath, rpf9VehicleRecipesError;
        private Dictionary<string, List<string>> Rpf9VehicleRecipes
        {
            get
            {
                if (rpf9VehicleRecipes != null) return rpf9VehicleRecipes;
                var rpfs = AllRpfs;
                if (rpfs == null) return null;
                var res = new Dictionary<string, List<string>>();
                Rpf9FileEntry src = null;
                foreach (var rpf in rpfs)
                {
                    if (rpf?.AllEntries == null) continue;
                    src = rpf.AllEntries.OfType<Rpf9FileEntry>().FirstOrDefault(fe => fe.NameLower == "compressedrecipetints.meta");
                    if (src != null) break;
                }
                if (src == null) { rpf9VehicleRecipesError = "compressedrecipetints.meta not found (common.rpf)"; rpf9VehicleRecipes = res; return res; }
                rpf9VehicleRecipesPath = src.Path;
                try
                {
                    var data = src.File.ExtractFile(src);
                    using (var xr = System.Xml.XmlReader.Create(new MemoryStream(data), new System.Xml.XmlReaderSettings { IgnoreWhitespace = true, IgnoreComments = true }))
                    {
                        string veh = null; var sec = new List<string>(); int depthSec = -1;
                        bool more = xr.Read();
                        while (more)
                        {
                            // ReadElementContentAsString leaves the reader on the next node: don't Read() past it
                            if (xr.NodeType == System.Xml.XmlNodeType.Element && xr.Name == "vehicleName")
                            { veh = xr.ReadElementContentAsString().Trim().ToLowerInvariant(); sec.Clear(); depthSec = -1; more = !xr.EOF; continue; }
                            if (xr.NodeType == System.Xml.XmlNodeType.Element && depthSec >= 0 && xr.Name == "Item" && xr.Depth == depthSec + 1)
                            { sec.Add(xr.ReadElementContentAsString().Trim()); more = !xr.EOF; continue; }
                            if (xr.NodeType == System.Xml.XmlNodeType.Element && xr.Name == "secondaryRecipes")
                            {
                                if (xr.IsEmptyElement) { Add(res, veh, sec); veh = null; }
                                else depthSec = xr.Depth;
                            }
                            else if (xr.NodeType == System.Xml.XmlNodeType.EndElement && xr.Name == "secondaryRecipes" && depthSec >= 0)
                            { Add(res, veh, sec); veh = null; depthSec = -1; }
                            more = xr.Read();
                        }
                    }
                }
                catch (Exception ex) { rpf9VehicleRecipesError = src.Path + ": " + ex.Message; }
                rpf9VehicleRecipes = res;
                return res;

                void Add(Dictionary<string, List<string>> d, string v, List<string> s)
                {
                    if (v == null) return;
                    if (!d.TryGetValue(v, out var l)) d[v] = l = new List<string>();
                    l.Add(s.Count == 0 ? "(base)" : string.Join("+", s));
                }
            }
        }
        /// <summary>Vehicle model name of a drawable file name: lowercase, no extension, no _hi/_mid/_lod/_vlod/_slod.</summary>
        private static string Rpf9VehicleStem(string name)
        {
            var stem = Path.GetFileNameWithoutExtension(name ?? "").ToLowerInvariant();
            foreach (var suf in new[] { "_hi", "_mid", "_lod", "_vlod", "_slod" })
                if (stem.EndsWith(suf)) { stem = stem.Substring(0, stem.Length - suf.Length); break; }
            return stem;
        }

        private Rpf9VehicleLivery rpf9Liveries;
        /// <summary>Brand recipe lookup over vehicle_metadata.rpf (built on first use: one pass over its .zmt files), or null.</summary>
        private Rpf9VehicleLivery Rpf9Liveries
        {
            get
            {
                if (rpf9Liveries != null) return rpf9Liveries;
                if (AllRpfs == null) return null;
                var files = Rpf9Index.VehicleMetadata;
                if (files.Count == 0) return null;
                rpf9Liveries = new Rpf9VehicleLivery(files);
                return rpf9Liveries;
            }
        }

        /// <summary>The brand liveries of a RPF9 vehicle drawable, for the viewer's Livery box.</summary>
        private class Rpf9LiveryInfo
        {
            public string Stem;
            public List<Rpf9VehicleLivery.Livery> Liveries = new List<Rpf9VehicleLivery.Livery>();
            public List<string> Labels = new List<string>();   // brand name per livery (from compressedrecipetints.meta)
            public string Tail = "";    // sticker brands and recipe errors, appended to every note
            public string Unavailable;  // why there is no lookup (null = looked up)
            public int Recipes;
        }

        /// <summary>Liveries of a RPF9 vehicle drawable; null when the drawable isn't a vehicle.</summary>
        private Rpf9LiveryInfo Rpf9LiveryInfoFor(string name)
        {
            var rec = Rpf9VehicleRecipes;
            var stem = Rpf9VehicleStem(name);
            if (rec == null || !rec.TryGetValue(stem, out var combos)) return null;   // not a vehicle: don't scan the recipes
            var li = new Rpf9LiveryInfo { Stem = stem };
            var lv = Rpf9Liveries;
            if (lv == null) { li.Unavailable = "livery: vehicle_metadata.rpf (packs.rpf\\packs\\base\\data\\vehicles) is not loaded, so the brand recipes can't be read"; return li; }
            Rpf9VehicleLivery.Result r;
            var cur = Cursor;
            Cursor = Cursors.WaitCursor;
            try { r = lv.Find(stem); }
            finally { Cursor = cur; }
            // recipe names are joaat hashes in the recipe files; compressedrecipetints.meta has the brand names as text
            var names = new Dictionary<uint, string>();
            foreach (var c in combos) foreach (var s in c.Split('+')) { var t = s.Trim(); if (t.Length > 0) names[Rpf9Psin.Joaat(t)] = t; }
            string Label(string recipe)
            {
                if (recipe != null && recipe.Length == 13 && recipe.StartsWith("hash_", StringComparison.OrdinalIgnoreCase) &&
                    uint.TryParse(recipe.Substring(5), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var h))
                    return names.TryGetValue(h, out var n) ? n : (Rpf9Strings.Get(h) ?? recipe);
                return recipe;
            }
            li.Recipes = r.Recipes;
            li.Liveries.AddRange(r.Liveries);
            li.Labels.AddRange(r.Liveries.Select(l => Label(l.Recipe)));
            var sb = new System.Text.StringBuilder();
            if (r.StickerRecipes.Count > 0) sb.Append("; sticker brands not drawn (sticker placement not decoded): " + string.Join(", ", r.StickerRecipes.Select(Label)));
            if (r.Errors.Count > 0) sb.Append("; recipe errors: " + string.Join("; ", r.Errors.Take(2)));
            li.Tail = sb.ToString();
            return li;
        }

        /// <summary>Status note for livery pick (index into li.Liveries, -1 = none).</summary>
        private static string Rpf9LiveryNote(Rpf9LiveryInfo li, int pick)
        {
            if (li == null) return null;
            if (li.Unavailable != null) return li.Unavailable;
            string s;
            if (pick >= 0 && pick < li.Liveries.Count)
            {
                var l = li.Liveries[pick];
                s = "livery " + li.Labels[pick] + " (texture " + l.Texture.ToString("x16") + ", recipe " + l.RecipeFile + ", data " + Path.GetFileName(l.DataFile ?? "") + ")"
                    + " drawn at uv2 (vertex slot 14): atlas B = slot, G = stop along the slot's 3 paints from the DATA paint lists, colours from "
                    + (l.PaintFile ?? "common_vehicle.zmt (not loaded)");
                if (li.Liveries.Count > 1) s += "; " + (li.Liveries.Count - 1) + " other livery(s) in the Livery box (Models tab)";
            }
            else if (li.Liveries.Count > 0) s = "livery: none (" + li.Liveries.Count + " in the Livery box, Models tab)";
            else s = "livery: none of " + li.Recipes + " brand recipe(s) for '" + li.Stem + "' has a livery texture";
            return s + li.Tail;
        }

        /// <summary>
        /// Puts the wheels of a RPF9 vehicle on its wheel bones (Rpf9VehicleLivery.FindWheels / AttachWheels); the wheel
        /// models come from levels.rpf\...\vehicles_wheels.rpf (&lt;asset&gt;_hi.zdr). Returns a status note, or null for non-vehicles.
        /// </summary>
        private string AttachRpf9Wheels(string name, List<Rpf9Drawable.Item> items, List<string> notes)
        {
            var rec = Rpf9VehicleRecipes;
            var stem = Rpf9VehicleStem(name);
            if (rec == null || !rec.ContainsKey(stem)) return null;
            var lv = Rpf9Liveries;
            if (lv == null) return "wheels: vehicle_metadata.rpf is not loaded";
            var ix = Rpf9Index;
            var cur = Cursor;
            Cursor = Cursors.WaitCursor;
            try
            {
                var w = lv.FindWheels(stem);
                return Rpf9VehicleLivery.AttachWheels(w, items, asset =>
                {
                    Rpf9FileEntry fe = null;
                    if (Rpf9Strings.Names64.TryGetValue(asset, out var an)) ix.ByHash.TryGetValue(Rpf9Strings.NameHash(an + "_hi"), out fe);
                    if (fe == null) ix.ByHash.TryGetValue(asset, out fe);
                    return fe;
                }, notes);
            }
            finally { Cursor = cur; }
        }

        /// <summary>Status note for a RPF9 vehicle drawable: where its paint recipes are, or null when the name has none.</summary>
        private string Rpf9VehicleRecipeNote(string name)
        {
            var rec = Rpf9VehicleRecipes;
            if (rec == null) return null;
            var stem = Rpf9VehicleStem(name);
            if (!rec.TryGetValue(stem, out var combos))
                return rpf9VehicleRecipesError != null && rec.Count == 0 ? "paint recipes unavailable: " + rpf9VehicleRecipesError : null;
            var brands = combos.Distinct().ToList();
            return "paint is per vehicle instance, not in this drawable: " + combos.Count + " recipe tint(s) for '" + stem + "' in " + rpf9VehicleRecipesPath
                + " (" + string.Join(", ", brands.Take(8)) + (brands.Count > 8 ? ", ..." : "") + "); shown as white."
                + " Brand art: recipes in packs.rpf\\...\\vehicle_metadata.rpf (unnamed .zmt) -> Livery mod -> livery data / stickers"
                + " (data.rpf 4709429e5ea758d5.zmt, sticker_layout_presets.zmt) -> TTDB textures; liveries map at uv2, sticker placement not decoded";
        }

        /// <summary>RPF9 secondary motion asset maps (*.zsmam), merged and decoded on first use.</summary>
        private Rpf9EntryIndex Rpf9SecMotionIndex
        {
            get
            {
                var ix = Rpf9Index;
                if (ix.SecMotion != null || ix.AssetMaps.Count == 0) return ix;
                var map = new Dictionary<ulong, ulong[]>();
                var users = new Dictionary<ulong, List<ulong>>();
                foreach (var fe in ix.AssetMaps)
                {
                    try
                    {
                        var data = fe.File.ExtractFile(fe);
                        if (data == null) { ix.SecMotionErrors.Add("unable to extract " + fe.Path); continue; }
                        foreach (var kv in Rpf9SecMotion.ReadAssetMap(data))
                        {
                            map[kv.Key] = map.TryGetValue(kv.Key, out var old) ? old.Concat(kv.Value).Distinct().ToArray() : kv.Value;
                            foreach (var z in kv.Value)
                            {
                                if (!users.TryGetValue(z, out var l)) users[z] = l = new List<ulong>();
                                if (!l.Contains(kv.Key)) l.Add(kv.Key);
                            }
                        }
                    }
                    catch (Exception ex) { ix.SecMotionErrors.Add(fe.Path + ": " + ex.Message); }
                }
                ix.SecMotion = map;
                ix.SecMotionUsers = users;
                return ix;
            }
        }
        private readonly List<KeyValuePair<string, Rpf9Anim.Dict>> rpf9ClipCache = new List<KeyValuePair<string, Rpf9Anim.Dict>>();
        /// <summary>RPF9 clip dictionaries (*.zcd) in the loaded archives, by lowercase name without extension.</summary>
        private Dictionary<string, Rpf9FileEntry> Rpf9ClipDicts => Rpf9Index.ClipDicts;

        /// <summary>Secondary motion (.zsm) linked to a RPF9 drawable through the loaded .zsmam asset maps.</summary>
        private List<KeyValuePair<string, Rpf9SecMotion.Zsm>> LoadRpf9SecMotion(Rpf9FileEntry drawable, List<string> notes)
        {
            var res = new List<KeyValuePair<string, Rpf9SecMotion.Zsm>>();
            var ix = Rpf9SecMotionIndex;
            if (ix.SecMotion == null || drawable == null) return res;
            if (!ix.SecMotion.TryGetValue(drawable.NameHash64, out var list)) return res;
            foreach (var h in list)
            {
                if (!ix.ByHash.TryGetValue(h, out var fe)) { notes.Add(h.ToString("x16") + ".zsm not in the loaded archives"); continue; }
                try
                {
                    var data = fe.File.ExtractFile(fe);
                    if (data == null) { notes.Add("unable to extract " + fe.Name); continue; }
                    res.Add(new KeyValuePair<string, Rpf9SecMotion.Zsm>(fe.Name, Rpf9SecMotion.Read(data)));
                }
                catch (Exception ex) { notes.Add(fe.Name + ": " + ex.Message); }
            }
            return res;
        }

                /// <summary>RPF9 audio wave container ('ADAT'): the AWC player (Opus decoded on play; the stream table is
        /// on its XML tab). Falls back to the text table if the container can't be listed.</summary>
        private void ViewRpf9Awc(string name, string path, byte[] data)
        {
            try
            {
                var sounds = Rpf9Awc.Sounds(data); //throws on a bad container, before any window opens
                AwcForm af = new AwcForm();
                af.Show();
                af.LoadRpf9(name, data, sounds);
                return;
            }
            catch (Exception ex)
            {
                UpdateStatus(name + ": can't list the sounds (" + ex.Message + "), showing the stream table");
            }
            string txt;
            Cursor = Cursors.WaitCursor;
            try { txt = Rpf9Awc.Summary(data, name); }
            catch (Exception ex) { txt = name + ": ADAT container not read: " + ex.Message; }
            finally { Cursor = Cursors.Default; }
            TextForm tf = new TextForm(this);
            tf.Show();
            tf.LoadReadOnlyText(name + ".txt", path, txt.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        }

        /// <summary>RPF9 external animation dictionary (.zad): text view. False when it doesn't read (falls back).</summary>
        private bool ViewRpf9Zad(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            string txt;
            Cursor = Cursors.WaitCursor;
            try { txt = Rpf9Anim.AnimDictionarySummary(data, e.VirtualSize); }
            catch (Exception) { return false; }
            finally { Cursor = Cursors.Default; }
            TextForm tf = new TextForm(this);
            tf.Show();
            tf.LoadReadOnlyText(name + ".txt", path, txt.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            return true;
        }

        /// <summary>RPF9 compiled script (.zscript): header, imports, disassembly. False when it doesn't read (falls back).</summary>
        private bool ViewRpf9Script(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            string txt;
            Cursor = Cursors.WaitCursor;
            try
            {
                var stems = new List<string>();
                if (e.Parent?.Files != null)
                    foreach (var f in e.Parent.Files)
                    {
                        var n = f.NameLower ?? "";
                        if (n.EndsWith(".zscript")) stems.Add(n.Substring(0, n.Length - 8));
                    }
                txt = Rpf9Script.Summary(data, name, stems);
            }
            catch (Exception) { return false; }
            finally { Cursor = Cursors.Default; }
            TextForm tf = new TextForm(this);
            tf.Show();
            tf.LoadReadOnlyText(name + ".txt", path, txt.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            return true;
        }

        /// <summary>RPF9 fwdbStore data (.zdatb): blocks, slots, label records. False when it doesn't read.</summary>
        private bool ViewRpf9Zdatb(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            string txt;
            Cursor = Cursors.WaitCursor;
            try { txt = Rpf9Zdatb.Summary(data, name); }
            catch (Exception) { return false; }
            finally { Cursor = Cursors.Default; }
            TextForm tf = new TextForm(this);
            tf.Show();
            tf.LoadReadOnlyText(name + ".txt", path, txt.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            return true;
        }

        /// <summary>RPF9 audio metadata (.rel): container summary, bank paths, objects with wave links.</summary>
        private void ViewRpf9Rel(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            string txt;
            Cursor = Cursors.WaitCursor;
            try { txt = Rpf9Rel.Summary(data, string.IsNullOrEmpty(e.NameLower) ? name : e.NameLower); }
            catch (Exception ex) { txt = name + ": audio .rel not read: " + ex.Message + "\r\n\r\n" + Rpf9Info.Summary(e, data); }
            finally { Cursor = Cursors.Default; }
            TextForm tf = new TextForm(this);
            tf.Show();
            tf.LoadReadOnlyText(name + ".txt", path, txt.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        }

        /// <summary>RPF9 file without a viewer: a text summary (TOC facts, decoded headers, pointer/array/string census).</summary>
        private void ViewRpf9Info(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            string txt;
            Cursor = Cursors.WaitCursor;
            try { txt = Rpf9Info.Summary(e, data) + "\r\n(Right-click > View Hex shows every byte.)"; }
            catch (Exception ex) { txt = "No summary: " + ex.Message; }
            finally { Cursor = Cursors.Default; }
            TextForm tf = new TextForm(this);
            tf.Show();
            tf.LoadReadOnlyText(name + ".txt", path, txt.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        }

        /// <summary>RPF9 .zsm / .zsmam: text view. Returns false for other files.</summary>
        private bool ViewRpf9SecMotion(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            var nl = e.NameLower ?? "";
            bool zsm = nl.EndsWith(".zsm"), zsmam = nl.EndsWith(".zsmam");
            if (!zsm && !zsmam) return false;
            string txt;
            Cursor = Cursors.WaitCursor;
            try
            {
                if (zsm)
                {
                    var z = Rpf9SecMotion.Read(data);
                    var ix = Rpf9SecMotionIndex;
                    var usedBy = new List<string>();
                    if (ix.SecMotionUsers != null && ix.SecMotionUsers.TryGetValue(e.NameHash64, out var users))
                        foreach (var u in users) usedBy.Add(ix.ByHash.TryGetValue(u, out var de) ? de.Path : u.ToString("x16"));
                    txt = Rpf9SecMotion.Summary(z, null, usedBy);
                    if (z.Type == 2 || z.Type == 1) txt = "Bone tags show as hashes here. Open one of the drawables under \"used by\" to see bone names and this motion on its skeleton.\r\n\r\n" + txt;
                }
                else
                {
                    var map = Rpf9SecMotion.ReadAssetMap(data);
                    var ix = Rpf9Index;
                    string N(ulong h) => ix.ByHash.TryGetValue(h, out var fe) ? fe.Path : h.ToString("x16");
                    var sb = new StringBuilder();
                    sb.AppendLine("Secondary motion asset map: " + map.Count + " drawables");
                    sb.AppendLine();
                    foreach (var kv in map.OrderBy(kv => N(kv.Key), StringComparer.OrdinalIgnoreCase))
                    {
                        sb.AppendLine(N(kv.Key));
                        foreach (var z in kv.Value) sb.AppendLine("    " + N(z));
                    }
                    txt = sb.ToString();
                }
            }
            catch (Exception ex) { txt = "Not a file this version understands: " + ex.Message; }
            finally { Cursor = Cursors.Default; }
            TextForm tf = new TextForm(this);
            tf.Show();
            tf.LoadReadOnlyText(name + ".txt", path, txt.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            return true;
        }
        /// <summary>ModelForm callback: RPF9 clip dictionary bound to the viewed skeleton (decoded dictionaries are cached).</summary>
        private YcdFile LoadRpf9ClipDict(string name, Skeleton skel, out string note)
        {
            note = null;
            if (!Rpf9ClipDicts.TryGetValue(name, out var fe)) return null;
            Rpf9Anim.Dict dict = null;
            int ci = rpf9ClipCache.FindIndex(kv => kv.Key == name);
            if (ci >= 0)
            {
                dict = rpf9ClipCache[ci].Value;
                rpf9ClipCache.RemoveAt(ci);
            }
            else
            {
                var data = fe.File.ExtractFile(fe);
                if (data == null) { note = "unable to extract " + fe.Path; return null; }
                dict = Rpf9Anim.Read(data, fe.VirtualSize);
            }
            rpf9ClipCache.Add(new KeyValuePair<string, Rpf9Anim.Dict>(name, dict));
            if (rpf9ClipCache.Count > 16) rpf9ClipCache.RemoveAt(0);
            var ycd = Rpf9Anim.ToYcd(dict, name, Rpf9Drawable.BoneHashMap(skel), out int matched, out int total);
            note = name + ": " + ycd.ClipMapEntries.Length + " clips, " + matched + "/" + total + " bone tracks match this skeleton"
                + (dict.Failed > 0 ? ", " + dict.Failed + " animations failed to decode" : "");
            return ycd;
        }

        /// <summary>
        /// RPF9: the rig skeleton of a metaped part, from the .zft whose name is the longest prefix of the part's
        /// name at an underscore (crm_dog_poodlestandard_m_00_fur_head_00 -> crm_dog_poodlestandard_m_00.zft).
        /// </summary>
        private Skeleton LoadRpf9Rig(Rpf9FileEntry part, out string rigName)
        {
            rigName = null;
            var nl = part?.NameLower ?? "";
            var stem = Path.GetFileNameWithoutExtension(nl);
            var frags = Rpf9Index.Fragments;
            for (int i = stem.LastIndexOf('_'); i > 0; i = stem.LastIndexOf('_', i - 1))
            {
                if (!frags.TryGetValue(stem.Substring(0, i), out var fe) || fe == part) continue;
                var sk = ReadRpf9Rig(fe);
                if (sk == null) continue;
                rigName = fe.Name;
                return sk;
            }
            return null;
        }

        private Skeleton ReadRpf9Rig(Rpf9FileEntry fe)
        {
            try
            {
                var data = fe?.File?.ExtractFile(fe);
                return data == null ? null : Rpf9Drawable.ReadSkeletonOnly(data, fe.VirtualSize);
            }
            catch (Exception) { return null; }
        }

        private class Rpf9RigInfo { public Rpf9FileEntry Entry; public HashSet<uint> Bones; public int Count; }
        private readonly Dictionary<RpfFile, List<Rpf9RigInfo>> rpf9Rigs = new Dictionary<RpfFile, List<Rpf9RigInfo>>();
        private static RpfFile Rpf9Root(RpfFileEntry fe)
        {
            var r = fe?.File;
            while (r?.Parent != null) r = r.Parent;
            return r;
        }

        /// <summary>
        /// The bone name hashes of the .zft skeletons in one top-level archive (read once per archive). Only the part's
        /// own archive is searched: character rigs sit next to their parts (packs.rpf: 2,865 .zft, about 2 s), while
        /// levels.rpf has 50,802 .zft (13 GB, about 5 minutes to read). Stops after 15 s.
        /// </summary>
        private List<Rpf9RigInfo> Rpf9RigsIn(RpfFile root)
        {
            if (root == null) return new List<Rpf9RigInfo>();
            if (rpf9Rigs.TryGetValue(root, out var list)) return list;
            list = new List<Rpf9RigInfo>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var fe in Rpf9Index.Fragments.Values)
            {
                if (Rpf9Root(fe) != root) continue;
                if (sw.ElapsedMilliseconds > 15000) break;
                var sk = ReadRpf9Rig(fe);
                var hm = Rpf9Drawable.BoneHashMap(sk);
                if (hm == null || sk.Bones.Items.Length < 20) continue;
                list.Add(new Rpf9RigInfo { Entry = fe, Bones = new HashSet<uint>(hm.Keys), Count = sk.Bones.Items.Length });
            }
            if (Rpf9Index.Fragments.Count > 0) rpf9Rigs[root] = list;
            return list;
        }

        /// <summary>
        /// RPF9: the rig for meshes that use these bones, when no name says which (hash-named parts, human kits name no
        /// fragment): the .zft skeleton (in the archive of <paramref name="near"/>) that has most of them, the smallest
        /// one of those. Null unless it has at least half.
        /// </summary>
        private Skeleton FindRpf9RigByBones(HashSet<uint> used, Rpf9FileEntry exclude, Rpf9FileEntry near, out string rigName)
        {
            rigName = null;
            if (used == null || used.Count == 0) return null;
            Rpf9RigInfo best = null; int bestHits = 0;
            foreach (var r in Rpf9RigsIn(Rpf9Root(near)))
            {
                if (r.Entry == exclude) continue;
                int hits = 0;
                foreach (var h in used) if (r.Bones.Contains(h)) hits++;
                if (hits > bestHits || (hits == bestHits && best != null && r.Count < best.Count)) { best = r; bestHits = hits; }
            }
            if (best == null || bestHits * 2 < used.Count) return null;
            var sk = ReadRpf9Rig(best.Entry);
            if (sk != null) rigName = best.Entry.Name + " (best bone match, " + bestHits + "/" + used.Count + ")";
            return sk;
        }

        private readonly Dictionary<uint, Rpf9FileEntry> rpf9BoneDonor = new Dictionary<uint, Rpf9FileEntry>(); // bone name hash -> a .zdd/.zft whose skeleton has it
        private readonly HashSet<uint> rpf9BoneNoDonor = new HashSet<uint>();                                    // searched everywhere, not found
        private readonly HashSet<Rpf9FileEntry> rpf9BoneScanned = new HashSet<Rpf9FileEntry>();

        /// <summary>
        /// RPF9: skeletons that have these bones (garment layer bones a part uses but another part carries, GM_L01_*).
        /// Reads skeletons of the parts' own archives first, then the rest, until every bone is found or about 20 s pass;
        /// remembers what it found for later kits.
        /// </summary>
        private IList<Skeleton> FindRpf9BoneDonors(HashSet<uint> miss, IList<Rpf9FileEntry> near)
        {
            var res = new List<Skeleton>();
            var left = new HashSet<uint>(miss.Where(h => !rpf9BoneNoDonor.Contains(h)));
            var useEntries = new List<Rpf9FileEntry>();
            foreach (var h in left.ToList())
                if (rpf9BoneDonor.TryGetValue(h, out var de)) { if (!useEntries.Contains(de)) useEntries.Add(de); }
            void Take(Rpf9FileEntry fe, Skeleton sk)
            {
                var hm = Rpf9Drawable.BoneHashMap(sk);
                if (hm == null) return;
                bool any = false;
                foreach (var h in hm.Keys)
                {
                    if (!rpf9BoneDonor.ContainsKey(h)) rpf9BoneDonor[h] = fe;
                    if (left.Remove(h)) any = true;
                }
                if (any) res.Add(sk);
            }
            foreach (var de in useEntries) Take(de, ReadRpf9Rig(de));
            if (left.Count == 0) return res;

            var ix = Rpf9Index;
            var nearFiles = new HashSet<RpfFile>(near.Where(x => x?.File != null).Select(x => x.File));
            // only the parts' own top-level archives (levels.rpf alone has 50,802 .zft that are never garment donors)
            var nearRoots = new HashSet<RpfFile>(near.Select(x => Rpf9Root(x)).Where(r => r != null));
            var cands = ix.ByHash.Values.Where(x => nearFiles.Contains(x.File))
                .Concat(ix.ByHash.Values.Where(x => !nearFiles.Contains(x.File) && nearRoots.Contains(Rpf9Root(x))))
                .Where(x => x.NameLower.EndsWith(".zdd") || x.NameLower.EndsWith(".zft"));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool complete = true;
            foreach (var fe in cands)
            {
                if (left.Count == 0) break;
                if (sw.ElapsedMilliseconds > 20000) { complete = false; break; }
                if (!rpf9BoneScanned.Add(fe)) continue;
                var sk = ReadRpf9Rig(fe);
                if (sk == null) continue;
                Take(fe, sk);
            }
            if (complete) rpf9BoneNoDonor.UnionWith(left);
            return res;
        }

        /// <summary>RPF9 .zdd with no rig by name: the rig by the bones its meshes use that its own skeleton lacks.</summary>
        private Skeleton FindRpf9RigForPart(byte[] data, Rpf9FileEntry part, out string rigName)
        {
            rigName = null;
            if (!(part?.NameLower ?? "").EndsWith(".zdd")) return null;
            try
            {
                var used = Rpf9Drawable.UsedBoneHashes(data, part.VirtualSize);
                var own = Rpf9Drawable.BoneHashMap(Rpf9Drawable.ReadSkeletonOnly(data, part.VirtualSize));
                if (own != null && used.All(h => own.ContainsKey(h))) return null;
                return FindRpf9RigByBones(used, part, part, out rigName);
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// RPF9 character kit (.zkit): pick an outfit and view all its parts as one model on one skeleton. Returns false
        /// to show the kit as XML instead (asked for, or nothing to show).
        /// </summary>
        private bool ViewRpf9Kit(string name, string path, byte[] data, Rpf9FileEntry e9)
        {
            Rpf9Kit kit;
            try
            {
                Cursor = Cursors.WaitCursor;
                kit = Rpf9Kit.Read(data, e9);
            }
            catch (Exception ex)
            {
                UpdateStatus(name + ": kit decode failed (" + ex.Message + "), showing it as metadata");
                return false;
            }
            finally { Cursor = Cursors.Default; }
            if (kit == null) return false;
            var ix = Rpf9Index;
            string PartName(Rpf9Kit.Part p) => ix.ByHash.TryGetValue(p.Drawable, out var pe) ? Path.GetFileNameWithoutExtension(pe.Name) : p.NameText;
            var outfits = new List<Rpf9Kit.Outfit>();
            var labels = new List<string>();
            foreach (var o in kit.Outfits)
            {
                var ps = kit.Resolve(o, out _);
                int found = ps.Count(p => ix.ByHash.ContainsKey(p.Drawable));
                if (found == 0) continue;
                outfits.Add(o);
                labels.Add(o.NameText + "  (" + found + " parts: " + string.Join(", ", ps.Where(p => ix.ByHash.ContainsKey(p.Drawable)).Select(PartName)) + ")");
            }
            if (outfits.Count == 0) { UpdateStatus(name + ": no outfit with parts in the loaded archives, showing the kit as metadata"); return false; }

            int pick = PickRpf9Outfit(name, labels);
            if (pick == -1) return false;   // XML
            if (pick < 0) return true;      // cancelled
            var outfit = outfits[pick];
            var parts = kit.Resolve(outfit, out uint frag);
            var notes = new List<string>();
            Rpf9Drawable.Item item = null;
            string rigNote = "";
            var partEntries = new List<Rpf9FileEntry>();
            Cursor = Cursors.WaitCursor;
            try
            {
                var kps = new List<Rpf9Drawable.KitPart>();
                foreach (var p in parts)
                {
                    if (!ix.ByHash.TryGetValue(p.Drawable, out var pe)) { notes.Add(p.NameText + " not in the loaded archives"); continue; }
                    var pd = pe.File.ExtractFile(pe);
                    if (pd == null) { notes.Add("unable to extract " + pe.Name); continue; }
                    kps.Add(new Rpf9Drawable.KitPart { Name = pe.Name, Data = pd, VirtualSize = pe.VirtualSize, TextureSwaps = kit.TextureSwaps(p) });
                    partEntries.Add(pe);
                }
                Skeleton rig = null; string rigName = null;
                if (frag != 0 && ix.FragmentsByJoaat.TryGetValue(frag, out var fe))
                {
                    rig = ReadRpf9Rig(fe);
                    if (rig != null) rigName = fe.Name;
                }
                if (rig == null)
                {
                    var used = new HashSet<uint>();
                    foreach (var kp in kps) { try { used.UnionWith(Rpf9Drawable.UsedBoneHashes(kp.Data, kp.VirtualSize)); } catch (Exception) { } }
                    rig = FindRpf9RigByBones(used, null, e9, out rigName);
                }
                item = Rpf9Drawable.ReadKit(Path.GetFileNameWithoutExtension(name) + " " + outfit.NameText, kps, rig, notes,
                    miss => FindRpf9BoneDonors(miss, partEntries));
                rigNote = rig != null ? ", on rig " + rigName : ", no rig found";
                if (item != null && item.MissingBones > 0) rigNote += " (" + item.MissingBones + " bones the meshes name aren't in the skeleton)";
            }
            finally { Cursor = Cursors.Default; }
            if (item == null)
            {
                MessageBox.Show("None of the outfit's parts decoded." + (notes.Count > 0 ? "\n" + string.Join("\n", notes.Take(5)) : ""), name);
                return true;
            }
            ShowRpf9Model(name, e9, new List<Rpf9Drawable.Item> { item }, notes, ", outfit " + outfit.NameText + " (" + partEntries.Count + " parts)" + rigNote, partEntries);
            return true;
        }

        /// <summary>Outfit chooser: index into labels, -1 = show as XML, -2 = cancelled.</summary>
        private int PickRpf9Outfit(string title, List<string> labels)
        {
            using (var f = new Form())
            {
                f.Text = title + ": pick an outfit";
                f.StartPosition = FormStartPosition.CenterParent;
                f.Size = new System.Drawing.Size(900, 420);
                f.MinimizeBox = false; f.MaximizeBox = false; f.ShowIcon = false; f.ShowInTaskbar = false;
                var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
                foreach (var l in labels) list.Items.Add(l);
                list.SelectedIndex = 0;
                var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 36, Padding = new Padding(4) };
                var ok = new Button { Text = "View model", DialogResult = DialogResult.OK, AutoSize = true };
                var xml = new Button { Text = "Show XML", DialogResult = DialogResult.Retry, AutoSize = true };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
                panel.Controls.Add(cancel); panel.Controls.Add(xml); panel.Controls.Add(ok);
                f.Controls.Add(list); f.Controls.Add(panel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                list.DoubleClick += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                var r = f.ShowDialog(this);
                if (r == DialogResult.Retry) return -1;
                if (r != DialogResult.OK || list.SelectedIndex < 0) return -2;
                return list.SelectedIndex;
            }
        }

        /// <summary>RPF9 drawables in the model viewer: textures, clip dictionaries, secondary motion of the source entries, status line.</summary>
        private void ShowRpf9Model(string name, RpfFileEntry e, List<Rpf9Drawable.Item> items, List<string> notes, string rigNote, List<Rpf9FileEntry> secMotionSources, Bounds bounds = null, string boundsNote = "")
        {
            int textured = 0, texShaders = 0;
            string texNote = "";
            string liveryNote = null;
            Rpf9LiveryInfo livInfo = null;
            int livPick = -1;
            try { livInfo = Rpf9LiveryInfoFor(name); if (livInfo != null && livInfo.Liveries.Count > 0) livPick = 0; liveryNote = Rpf9LiveryNote(livInfo, livPick); }
            catch (Exception ex) { liveryNote = "livery lookup failed: " + ex.Message; livInfo = null; livPick = -1; Cursor = Cursors.Default; }
            string wheelNote = null;
            try { wheelNote = AttachRpf9Wheels(name, items, notes); }
            catch (Exception ex) { wheelNote = "wheels failed: " + ex.Message; Cursor = Cursors.Default; }
            Rpf9TextureStore store = null;
            // livery texture pick -> (shaders textured, note suffix)
            string LiveryShaderNote(ulong key) => key == 0 ? "" : (store.LiveryShaders == 0 ? " (texture missing, or no vehicle paint shader with a uv2 mesh to put it on)" : " (on " + store.LiveryShaders + " paint shader(s))")
                + (store.LiveryInfo.Length > 0 ? "; " + store.LiveryInfo : "");
            Cursor = Cursors.WaitCursor;
            try
            {
                store = Rpf9Textures;
                if (store != null && store.KeyCount > 0)
                {
                    int errs = store.Errors.Count;
                    ulong liveryKey = livPick >= 0 ? livInfo.Liveries[livPick].Texture : 0;
                    textured = store.Apply(items, liveryKey, livPick >= 0 ? livInfo.Liveries[livPick].Stops : null);
                    liveryNote += LiveryShaderNote(liveryKey);
                    if (store.Errors.Count > errs) texNote = "; texture errors: " + string.Join("; ", store.Errors.Skip(errs).Take(2));
                }
                else { texNote = "; no TTDB texture packs (*.ttpf) found"; store = null; }
            }
            catch (Exception ex) { texNote = "; textures failed: " + ex.Message; }
            finally { Cursor = Cursors.Default; }
            texShaders = items.Sum(i => i.TexRefs.Select(t => t.Shader).Distinct().Count());
            var gf = Rpf9Drawable.ToGameFile(name, e, items);
            if (gf == null)
            {
                MessageBox.Show("No drawable this version understands." + (notes.Count > 0 ? "\n" + string.Join("\n", notes.Take(5)) : ""), name);
                return;
            }
            if (bounds != null && gf is YdrFile ydrb && ydrb.Drawable != null) ydrb.Drawable.Bound = bounds;
            ModelForm f9 = new ModelForm(this);
            f9.Show();
            if (gf is YdrFile ydr9) f9.LoadModel(ydr9);
            else if (gf is YddFile ydd9) f9.LoadModels(ydd9);
            if (livInfo != null && livInfo.Liveries.Count > 0 && store != null)
            {
                var labels = livInfo.Liveries.Select((l, i) => livInfo.Labels[i] + " (" + l.Texture.ToString("x16") + ")").ToList();
                f9.SetRpf9Liveries(labels, livPick, idx =>
                {
                    bool ok = idx >= 0 && idx < livInfo.Liveries.Count;
                    ulong key = ok ? livInfo.Liveries[idx].Texture : 0;
                    store.Apply(items, key, ok ? livInfo.Liveries[idx].Stops : null);
                    return name + ": " + Rpf9LiveryNote(livInfo, idx) + LiveryShaderNote(key);
                });
            }
            int nbones = items.Max(i => i.Bones);
            string animNote = "";
            if (nbones > 0)
            {
                var clipDicts = Rpf9ClipDicts;
                if (clipDicts.Count > 0) f9.SetRpf9Clips(clipDicts.Keys, LoadRpf9ClipDict);
                animNote = ", " + nbones + " bones" + rigNote + (clipDicts.Count > 0 ? " (type a clip dictionary name to play clips)" : " (no .zcd clip dictionaries loaded)");
            }
            else animNote = rigNote;
            var smNotes = new List<string>();
            var secMotion = new List<KeyValuePair<string, Rpf9SecMotion.Zsm>>();
            foreach (var src in secMotionSources) secMotion.AddRange(LoadRpf9SecMotion(src, smNotes));
            if (secMotion.Count > 0)
            {
                int bound = f9.SetRpf9SecMotion(secMotion);
                animNote += ", " + secMotion.Count + " secondary motion (" + string.Join(", ", secMotion.GroupBy(z => z.Value.Type).OrderBy(g => g.Key).Select(g => g.Count() + " " + Rpf9SecMotion.Zsm.TypeName(g.Key)))
                    + (bound < secMotion.Count ? "; " + (secMotion.Count - bound) + " with no matching bones" : "") + ")";
            }
            if (smNotes.Count > 0) notes.AddRange(smNotes);
            try { var vn = Rpf9VehicleRecipeNote(name); if (vn != null) notes.Insert(0, vn); }
            catch (Exception ex) { notes.Add("paint recipes failed: " + ex.Message); }
            if (wheelNote != null) notes.Insert(0, wheelNote);
            if (liveryNote != null) notes.Insert(0, liveryNote);
            int ntri = items.Sum(i => i.Triangles);
            UpdateStatus(name + ": " + items.Count + " drawable(s), " + ntri.ToString("N0") + " triangles" + animNote + boundsNote + ", " + textured + "/" + texShaders + " shaders textured" + texNote + (notes.Count > 0 ? "; " + notes.Count + " notes: " + string.Join("; ", notes.Take(3)) : ""));
        }

        private void ViewRpf9Model(string name, string path, byte[] data, Rpf9FileEntry e)
        {
            if (e.NameLower.EndsWith(".zbn"))
            {
                //RPF9 physics bounds
                Bounds bnd;
                string bsum;
                try { bnd = Rpf9Bounds.Read(data, (int)e.VirtualSize, ".zbn", out bsum); }
                catch (Exception ex) { MessageBox.Show("Couldn't read the bounds: " + ex.Message, name); ViewHex(name, path, data); return; }
                if (bnd == null) { MessageBox.Show("No bound in this file.", name); ViewHex(name, path, data); return; }
                var ybn9 = new YbnFile { Name = name, RpfFileEntry = e, Bounds = bnd, Loaded = true };
                ModelForm fb = new ModelForm(this);
                fb.Show();
                fb.LoadModel(ybn9);
                UpdateStatus(name + ": " + bsum + " (RPF9 material ids aren't mapped, so everything is grey)");
                return;
            }
            if (e.NameLower.EndsWith(".znv"))
            {
                //RPF9 navmesh
                YnvFile ynv9;
                Rpf9Navmesh.Info ninfo;
                try { ynv9 = Rpf9Navmesh.Read(data, name, e, out ninfo); }
                catch (Exception ex) { MessageBox.Show("Couldn't read the navmesh: " + ex.Message, name); ViewHex(name, path, data); return; }
                ModelForm fn = new ModelForm(this);
                fn.Show();
                fn.LoadNavmesh(ynv9);
                UpdateStatus(name + ": " + ninfo.Summary);
                return;
            }
            //RPF9 drawable / drawable dictionary / fragment
            var notes = new List<string>();
            List<Rpf9Drawable.Item> items;
            string rigNote = "";
            Cursor = Cursors.WaitCursor;
            try
            {
                var rig = LoadRpf9Rig(e, out string rigName) ?? FindRpf9RigForPart(data, e, out rigName);
                items = Rpf9Drawable.Read(data, e.VirtualSize, notes, rig);
                if (items.Any(i => i.RigUse == 2)) rigNote = ", own skeleton attached to rig " + rigName;
                else if (items.Any(i => i.RigUse == 1)) rigNote = ", skinned to rig " + rigName;
                int miss = items.Sum(i => i.MissingBones);
                if (miss > 0) rigNote += " (" + miss + " bones the mesh names aren't in the skeleton; open the character's .zkit for the whole outfit)";
            }
            finally { Cursor = Cursors.Default; }
            if (items.Count == 0)
            {
                MessageBox.Show("No drawable this version understands." + (notes.Count > 0 ? "\n" + string.Join("\n", notes.Take(5)) : ""), name);
                ViewHex(name, path, data);
                return;
            }
            Bounds fragBound = null;
            string fragBoundNote = "";
            if (e.NameLower.EndsWith(".zft"))
            {
                try
                {
                    fragBound = Rpf9Bounds.Read(data, (int)e.VirtualSize, ".zft", out string bs);
                    if (fragBound != null) fragBoundNote = ", collision: " + bs + " (tick Show collision meshes)";
                }
                catch (Exception ex) { notes.Add("bounds: " + ex.Message); }
            }
            ShowRpf9Model(name, e, items, notes, rigNote, new List<Rpf9FileEntry> { e }, fragBound, fragBoundNote);
        }
    }
}
