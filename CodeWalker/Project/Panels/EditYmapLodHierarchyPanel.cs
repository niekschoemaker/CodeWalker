using CodeWalker.GameFiles;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CodeWalker.Project.Panels
{
    public partial class EditYmapLodHierarchyPanel : ProjectPanel
    {
        public ProjectForm ProjectForm;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public YmapFile? Ymap { get; set; }

        private List<YmapFile> CurrentYmaps = new List<YmapFile>();
        private HashSet<YmapEntityDef> CurrentEntities = new HashSet<YmapEntityDef>();
        private Dictionary<YmapEntityDef, List<YmapEntityDef>> ChildMap = new Dictionary<YmapEntityDef, List<YmapEntityDef>>();
        private YmapEntityDef? MarkedParent = null;

        private Dictionary<uint, YmapFile> LoadedYmaps = new Dictionary<uint, YmapFile>(); //of this hierarchy, not necessarily in the project
        private HashSet<YmapFile> IncompleteYmaps = new HashSet<YmapFile>(); //with child ymaps that aren't loaded, so children are missing
        private List<uint> PendingYmapHashes = new List<uint>();
        private Timer? LoadTimer = null;
        private int LoadAttempts = 0;
        private long LastAutoRefreshTime = 0;
        private bool AutoRefreshPending = false;

        public EditYmapLodHierarchyPanel(ProjectForm projectForm)
        {
            ProjectForm = projectForm;
            InitializeComponent();
            Disposed += (s, e) => { LoadTimer?.Dispose(); LoadTimer = null; };
        }

        public void SetYmap(YmapFile ymap)
        {
            var ymapchanged = (ymap != Ymap);
            Ymap = ymap;
            Tag = ymap;
            UpdateFormTitle();
            if (ymapchanged) GraphView.ResetNavigation(); //allow auto-fit again for the new hierarchy
            BeginLoadHierarchy();
            RefreshHierarchy(!ymapchanged); //keep node positions when re-showing the same hierarchy
        }


        private static uint GetYmapNameHash(YmapFile ymap)
        {
            //the file name comes first: the name inside grass ymaps is the one of the ymap they belong to.
            var entry = ymap.RpfFileEntry;
            if ((entry != null) && (entry.ShortNameHash != 0)) return entry.ShortNameHash;
            if (!string.IsNullOrEmpty(entry?.Name)) return JenkHash.GenHashLower(entry.GetShortNameSpan());
            return ymap._CMapData.name;
        }

        private void BeginLoadHierarchy()
        {
            //find the full ymap LOD hierarchy this ymap belongs to (via the cache.dat map hierarchy), and load all of its
            //ymaps. They're only added to the project once they're edited.
            PendingYmapHashes.Clear();
            LoadedYmaps.Clear();
            LoadAttempts = 0;

            var gfc = ProjectForm.GameFileCache;
            if ((Ymap == null) || (gfc == null) || !gfc.IsInited) return;

            //walk up to the root of the hierarchy.
            var hash = GetYmapNameHash(Ymap);
            var node = gfc.GetMapNode(hash);
            if ((node == null) && (Ymap._CMapData.parent != 0)) //custom ymap parented to a vanilla one
            {
                node = gfc.GetMapNode(Ymap._CMapData.parent.Hash);
            }
            while ((node != null) && (node.ParentName != 0))
            {
                var pnode = gfc.GetMapNode(node.ParentName.Hash);
                if (pnode == null) break;
                node = pnode;
            }

            //collect the whole subtree from the root down.
            LoadedYmaps[hash] = Ymap;
            CollectMapNodeNames(node, PendingYmapHashes, 0);
            PendingYmapHashes.Remove(hash);

            ProcessPendingYmaps();
        }

        private static void CollectMapNodeNames(MapDataStoreNode? node, List<uint> hashes, int depth)
        {
            if ((node == null) || (depth > 10)) return;
            hashes.Add(node.Name.Hash);
            if (node.Children != null)
            {
                foreach (var child in node.Children)
                {
                    CollectMapNodeNames(child, hashes, depth + 1);
                }
            }
        }

        private void ProcessPendingYmaps()
        {
            var gfc = ProjectForm.GameFileCache;
            var projymaps = ProjectForm.CurrentProjectFile?.YmapFiles;

            for (int i = PendingYmapHashes.Count - 1; i >= 0; i--)
            {
                var hash = PendingYmapHashes[i];
                var ymap = projymaps?.Find(y => GetYmapNameHash(y) == hash)
                    ?? gfc.GetYmap(hash); //also (re)enqueues the load if not loaded yet
                if (ymap == null) continue; //the cache can be full, so try again
                if (!ymap.Loaded) continue; //still loading - check again on the next timer tick

                PendingYmapHashes.RemoveAt(i);
                LoadedYmaps[hash] = ymap;
                AutoRefreshPending = true;
            }

            bool keepPolling = (PendingYmapHashes.Count > 0) && (LoadAttempts++ < 60); //keep polling for up to ~15 seconds

            //rebuilding the graph isn't free, so while ymaps are still streaming in, refresh at most once a second.
            var now = Environment.TickCount64;
            if (AutoRefreshPending && (!keepPolling || ((now - LastAutoRefreshTime) >= 1000)))
            {
                LastAutoRefreshTime = now;
                AutoRefreshPending = false;
                RefreshHierarchy(false); //fresh layout while the hierarchy is still streaming in
            }

            if (keepPolling)
            {
                if (LoadTimer == null)
                {
                    LoadTimer = new Timer();
                    LoadTimer.Interval = 250;
                    LoadTimer.Tick += (s, e) => { LoadTimer.Stop(); ProcessPendingYmaps(); };
                }
                LoadTimer.Start();
            }
        }

        private void UpdateFormTitle()
        {
            Text = "LOD Hierarchy" + ((Ymap != null) ? (" - " + Ymap.Name) : string.Empty);
        }

        private YmapEntityDef? SelectedEntity
        {
            get { return GraphView.SelectedEntity; }
        }


        public void RefreshHierarchy(bool preservePositions = true)
        {
            var selents = GraphView.SelectedEntities;

            CollectYmaps();
            RunLocked(() =>
            {
                ConnectYmaps();
                BuildChildMap();
            });

            //keep the user's pan/zoom once they've started navigating; auto-fit otherwise.
            GraphView.SetData(CurrentYmaps, CurrentEntities, ChildMap, IncompleteYmaps, selents, !GraphView.UserNavigated, preservePositions);

            if ((MarkedParent != null) && !CurrentEntities.Contains(MarkedParent))
            {
                MarkedParent = null;
            }
            GraphView.MarkedEntity = MarkedParent;

            UpdateDetails();
            UpdateButtonStates();
        }

        private void CollectYmaps()
        {
            CurrentYmaps.Clear();
            IncompleteYmaps.Clear();
            if (Ymap == null) return;

            //the ymaps in the project replace the ones with the same name from the game.
            var byname = new Dictionary<uint, YmapFile>(LoadedYmaps);
            foreach (var y in ProjectForm.CurrentProjectFile?.YmapFiles ?? [])
            {
                if (y.Loaded || (y.AllEntities != null)) byname[GetYmapNameHash(y)] = y;
            }
            byname[GetYmapNameHash(Ymap)] = Ymap;

            var children = byname.Values.ToLookup(y => (uint)y._CMapData.parent);
            var root = Ymap;
            var visited = new HashSet<YmapFile>() { root };
            while (byname.TryGetValue(root._CMapData.parent, out var parent) && visited.Add(parent))
            {
                root = parent;
            }

            CurrentYmaps.Add(root);
            visited = new HashSet<YmapFile>() { root };
            for (int i = 0; i < CurrentYmaps.Count; i++) //grows while going down the hierarchy
            {
                var hash = GetYmapNameHash(CurrentYmaps[i]);
                if (hash == 0) continue; //no name, so nothing can have it as parent
                foreach (var child in children[hash])
                {
                    if (visited.Add(child)) CurrentYmaps.Add(child);
                }

                var gfc = ProjectForm.GameFileCache;
                if ((gfc == null) || !gfc.IsInited) continue;
                var node = gfc.GetMapNode(hash);
                //game files without a node (replaced by the ones from a DLC): the children aren't known
                var incomplete = (node != null) ? (node.Children?.Any(c => !byname.ContainsKey(c.Name)) ?? false) : (gfc.GetYmapEntry(hash) != null);
                if (incomplete) IncompleteYmaps.Add(CurrentYmaps[i]);
            }
        }

        private void ConnectYmaps()
        {
            //make sure cross-ymap entity Parent references are resolved for all ymaps in view.
            var byname = new Dictionary<uint, YmapFile>();
            foreach (var y in CurrentYmaps)
            {
                byname[GetYmapNameHash(y)] = y;
            }
            foreach (var y in CurrentYmaps)
            {
                if (byname.TryGetValue(y._CMapData.parent, out var parent) && (y.Parent != parent) && (y != parent))
                {
                    y.ConnectToParent(parent);
                }
            }
        }

        private void BuildChildMap()
        {
            CurrentEntities.Clear();
            ChildMap.Clear();

            foreach (var y in CurrentYmaps)
            {
                if (y.AllEntities == null) continue;
                foreach (var ent in y.AllEntities)
                {
                    if (ent != null) CurrentEntities.Add(ent);
                }
            }

            foreach (var ent in CurrentEntities)
            {
                var p = ent.Parent;
                if ((p == null) || !CurrentEntities.Contains(p)) continue;
                if (!ChildMap.TryGetValue(p, out var clist))
                {
                    clist = new List<YmapEntityDef>();
                    ChildMap[p] = clist;
                }
                clist.Add(ent);

                p.LinkChild(ent); //those from other ymaps aren't linked yet
            }
        }

        private static string LodLevelString(rage__eLodType t)
        {
            return LodHierarchyGraphControl.LodLevelString(t);
        }

        private static int LodDepth(rage__eLodType t)
        {
            return LodHierarchyGraphControl.LodDepth(t);
        }


        private void UpdateDetails()
        {
            var ents = GraphView.SelectedEntities;
            if (ents.Length > 1)
            {
                const int maxlist = 30;
                var msb = new StringBuilder();
                msb.AppendLine(ents.Length.ToString() + " entities selected:");
                for (int i = 0; (i < ents.Length) && (i < maxlist); i++)
                {
                    var e = ents[i];
                    msb.AppendLine(e.Name + " [" + LodLevelString(e._CEntityDef.lodLevel) + "] (" + (e.Ymap?.Name ?? "?") + ")");
                }
                if (ents.Length > maxlist)
                {
                    msb.AppendLine("... and " + (ents.Length - maxlist).ToString() + " more");
                }
                DetailsTextBox.Text = msb.ToString();
                return;
            }

            var ent = SelectedEntity;
            if (ent == null)
            {
                DetailsTextBox.Text = "(No entity selected)";
                return;
            }
            int actual = ChildMap.TryGetValue(ent, out var clist) ? clist.Count : 0;
            var sb = new StringBuilder();
            sb.AppendLine("Archetype: " + ent.Name);
            sb.AppendLine("Ymap: " + (ent.Ymap?.Name ?? "(none)"));
            sb.AppendLine("Index: " + ent.Index.ToString());
            sb.AppendLine("Position: " + FloatUtil.GetVector3String(ent.Position));
            sb.AppendLine("Lod level: " + LodLevelString(ent._CEntityDef.lodLevel));
            sb.AppendLine("Lod dist: " + FloatUtil.ToString(ent._CEntityDef.lodDist));
            sb.AppendLine("Child lod dist: " + FloatUtil.ToString(ent._CEntityDef.childLodDist));
            sb.AppendLine("Num children: " + ent._CEntityDef.numChildren.ToString() + " (actual: " + actual.ToString() + ")");
            sb.AppendLine("Parent index: " + ent._CEntityDef.parentIndex.ToString());
            sb.AppendLine("Parent: " + (ent.Parent?.Name ?? "(none)"));
            sb.AppendLine("Parent ymap: " + (ent.Parent?.Ymap?.Name ?? "(none)"));
            sb.AppendLine("LOD in parent ymap flag: " + ent.LodInParentYmap.ToString());
            DetailsTextBox.Text = sb.ToString();
        }

        private void UpdateButtonStates()
        {
            var ents = GraphView.SelectedEntities;
            var ent = SelectedEntity;
            bool any = (ents.Length > 0);
            bool anyparent = false;
            foreach (var e in ents)
            {
                if (e.Parent != null) { anyparent = true; break; }
            }
            DeleteEntityButton.Enabled = any;
            DeleteEntityButton.Text = (ents.Length > 1) ? ("Delete " + ents.Length.ToString() + " Entities") : "Delete Entity";
            UnlinkParentButton.Enabled = anyparent;
            MarkParentButton.Enabled = (ent != null) && (ents.Length == 1); //marking needs an unambiguous single selection
            SetParentButton.Enabled = (MarkedParent != null) && any && !((ents.Length == 1) && (ents[0] == MarkedParent));
            GotoButton.Enabled = (ent != null) && (ProjectForm?.WorldForm != null);
            MarkedParentLabel.Text = (MarkedParent != null)
                ? ("Marked parent: " + MarkedParent.Name + " (" + (MarkedParent.Ymap?.Name ?? "?") + ")")
                : "Marked parent: (none)";
        }

        private void RunLocked(Action a)
        {
            var wf = ProjectForm?.WorldForm;
            if (wf != null)
            {
                lock (wf.RenderSyncRoot)
                {
                    a();
                }
            }
            else
            {
                a();
            }
        }

        private static HashSet<YmapFile> LinkedYmaps(IEnumerable<YmapEntityDef> ents)
        {
            //changing the LOD parent of an entity also changes the child count of its old parent.
            var ymaps = new HashSet<YmapFile>();
            foreach (var ent in ents)
            {
                ymaps.Add(ent.Ymap);
                if (ent.Parent?.Ymap != null) ymaps.Add(ent.Parent.Ymap);
            }
            return ymaps;
        }


        private void DeleteSelectedEntity()
        {
            var ents = GraphView.SelectedEntities;
            if (ents.Length == 0) return;

            if (ents.Any(e => IncompleteYmaps.Contains(e.Ymap)))
            {
                if (MessageBox.Show("Not all child .ymap files are loaded. LOD children in those would get the wrong parent.\n\nContinue anyway?", "LOD hierarchy not complete", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            }

            bool delchildren = DeleteChildrenCheckBox.Checked;

            //gather the full set that will go, for an accurate confirmation.
            var doomed = new HashSet<YmapEntityDef>();
            foreach (var ent in ents)
            {
                GatherSubtree(ent, doomed, delchildren);
            }
            int desccount = doomed.Count - new HashSet<YmapEntityDef>(ents).Count;

            var msg = new StringBuilder();
            if (ents.Length == 1)
            {
                msg.AppendLine("Delete entity " + ents[0].Name + " from " + (ents[0].Ymap?.Name ?? "?") + "?");
            }
            else
            {
                msg.AppendLine("Delete " + ents.Length.ToString() + " selected entities?");
            }
            if (delchildren && (desccount > 0))
            {
                msg.AppendLine();
                msg.AppendLine(desccount.ToString() + " LOD descendant(s) will also be DELETED.");
            }
            else if (!delchildren)
            {
                bool anychildren = false;
                foreach (var ent in ents)
                {
                    if (ChildMap.TryGetValue(ent, out var cl) && (cl.Count > 0)) { anychildren = true; break; }
                }
                if (anychildren)
                {
                    msg.AppendLine();
                    msg.AppendLine("LOD children that aren't deleted will be kept, without a LOD parent.");
                }
            }
            msg.AppendLine();
            msg.Append("This operation cannot be undone.");
            if (MessageBox.Show(msg.ToString(), "Confirm delete", MessageBoxButtons.YesNo) != DialogResult.Yes) return;

            if (!ProjectForm.DeleteYmapEntities(doomed)) return;

            RefreshHierarchy();
        }

        private void GatherSubtree(YmapEntityDef? ent, HashSet<YmapEntityDef> result, bool includeChildren)
        {
            if ((ent == null) || !result.Add(ent)) return;
            if (!includeChildren) return;
            if (ChildMap.TryGetValue(ent, out var clist))
            {
                foreach (var child in clist)
                {
                    GatherSubtree(child, result, true);
                }
            }
        }

        private void UnlinkSelectedEntity()
        {
            UnlinkEntities(GraphView.SelectedEntities);
        }

        private void UnlinkEntities(YmapEntityDef[] candidates)
        {
            var ents = new List<YmapEntityDef>();
            foreach (var e in candidates)
            {
                if (e?.Parent != null) ents.Add(e);
            }
            if (ents.Count == 0) return;

            string msg = (ents.Count == 1)
                ? ("Unlink " + ents[0].Name + " from its LOD parent " + ents[0].Parent?.Name + "?\nIt will become an orphan (parentIndex -1), and the parent's numChildren will be decremented.")
                : ("Unlink " + ents.Count.ToString() + " entities from their LOD parents?\nThey will become orphans (parentIndex -1), and their parents' numChildren will be decremented.");
            if (MessageBox.Show(msg, "Confirm unlink", MessageBoxButtons.YesNo) != DialogResult.Yes) return;

            var changed = LinkedYmaps(ents);
            if (!ProjectForm.AddYmapsForEditing(changed)) return;

            RunLocked(() =>
            {
                foreach (var ent in ents)
                {
                    ent.SetLodParent(null);
                }
            });
            ProjectForm.ShowYmapChanges(changed);

            RefreshHierarchy();
        }

        private void SetParentOfSelectedEntity()
        {
            SetParentForEntities(GraphView.SelectedEntities, MarkedParent);
        }

        private void SetParentForEntities(YmapEntityDef[] candidates, YmapEntityDef? newp)
        {
            if (newp == null) return;

            //candidates: entities that aren't the new parent and aren't already its children,
            //excluding any that would create a cycle (the new parent being their own LOD descendant).
            var targets = new List<YmapEntityDef>();
            int cycleskips = 0;
            foreach (var ent in candidates)
            {
                if ((ent == null) || (ent == newp) || (ent.Parent == newp)) continue;
                bool cycle = false;
                var test = newp;
                while (test != null)
                {
                    if (test == ent) { cycle = true; break; }
                    test = test.Parent;
                }
                if (cycle) { cycleskips++; continue; }
                targets.Add(ent);
            }
            if (targets.Count == 0)
            {
                if (cycleskips > 0)
                {
                    MessageBox.Show("Can't set parent: " + newp.Name + " is a LOD descendant of the selected entit" + ((cycleskips == 1) ? "y" : "ies") + ".");
                }
                return;
            }

            var warnings = new StringBuilder();
            int pdepth = LodDepth(newp._CEntityDef.lodLevel);
            if (newp._CEntityDef.lodLevel == rage__eLodType.LODTYPES_DEPTH_ORPHANHD)
            {
                warnings.AppendLine("- The new parent's lod level is ORPHANHD - orphans can't have LOD children in the game.");
            }
            int levelissues = 0;
            int orderissues = 0;
            foreach (var ent in targets)
            {
                if ((newp._CEntityDef.lodLevel != rage__eLodType.LODTYPES_DEPTH_ORPHANHD) && (pdepth <= LodDepth(ent._CEntityDef.lodLevel))) levelissues++;
                if ((newp.Ymap == ent.Ymap) && (newp.Index > ent.Index)) orderissues++;
            }
            if (levelissues > 0)
            {
                warnings.AppendLine("- " + levelissues.ToString() + " entit" + ((levelissues == 1) ? "y's" : "ies'") + " lod level is not below the new parent's (" + LodLevelString(newp._CEntityDef.lodLevel) + ").");
            }
            if (orderissues > 0)
            {
                warnings.AppendLine("- " + orderissues.ToString() + " entit" + ((orderissues == 1) ? "y" : "ies") + " come(s) before the parent's index in the same ymap - the game requires parents to come before children within a ymap.");
            }
            if (cycleskips > 0)
            {
                warnings.AppendLine("- " + cycleskips.ToString() + " selected entit" + ((cycleskips == 1) ? "y" : "ies") + " skipped (would create a LOD cycle).");
            }
            if (warnings.Length > 0)
            {
                if (MessageBox.Show("Possible problems with this LOD parent assignment:\n" + warnings.ToString() + "\nContinue anyway?", "LOD chain warning", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            }

            //a ymap has one parent ymap, and entities can only have LOD parents in there or in their own ymap.
            var childymaps = new List<YmapFile>();
            var pname = GetYmapNameHash(newp.Ymap);
            foreach (var cymap in targets.Select(e => e.Ymap).Distinct())
            {
                if ((cymap == newp.Ymap) || (cymap._CMapData.parent == pname)) continue;
                if (cymap.AllEntities.Any(e => e.LodInParentYmap && !targets.Contains(e)))
                {
                    MessageBox.Show("Other entities in " + cymap.Name + " have their LOD parent in another .ymap, so its parent can't be changed to " + newp.Ymap.Name + ".", "Can't set parent");
                    return;
                }
                childymaps.Add(cymap);
            }
            if (childymaps.Count > 0)
            {
                if (MessageBox.Show("Entities can only have a LOD parent in the parent .ymap of their own .ymap.\n\nSet the parent of " + string.Join(", ", childymaps.Select(y => y.Name)) + " to " + newp.Ymap.Name + "?", "Set ymap parent", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            }

            var changed = LinkedYmaps(targets);
            changed.Add(newp.Ymap);
            if (!ProjectForm.AddYmapsForEditing(changed)) return;

            RunLocked(() =>
            {
                foreach (var ent in targets)
                {
                    ent.SetLodParent(newp);
                }
                foreach (var cymap in childymaps)
                {
                    cymap._CMapData.parent = pname;
                    cymap.ConnectToParent(newp.Ymap);
                }
            });
            ProjectForm.ShowYmapChanges(changed);

            RefreshHierarchy();
        }

        private void RecalcLodValues()
        {
            if (CurrentEntities.Count == 0) return;

            if (MessageBox.Show("Recalculate numChildren and childLodDist for all " + CurrentEntities.Count.ToString() + " entities in view, from the actual LOD hierarchy?", "Confirm recalculate", MessageBoxButtons.YesNo) != DialogResult.Yes) return;

            var updates = new Dictionary<YmapEntityDef, (uint NumChildren, float ChildLodDist)>();
            foreach (var ent in CurrentEntities)
            {
                if (IncompleteYmaps.Contains(ent.Ymap)) continue; //would count too few children

                var children = ChildMap.TryGetValue(ent, out var clist) ? clist : [];
                var count = (uint)children.Count;
                var dist = (count > 0) ? children.Max(c => c._CEntityDef.lodDist) : ent._CEntityDef.childLodDist;
                if ((ent._CEntityDef.numChildren != count) || (ent._CEntityDef.childLodDist != dist))
                {
                    updates[ent] = (count, dist);
                }
            }

            var skipped = (IncompleteYmaps.Count > 0) ? ("\n\nSkipped " + IncompleteYmaps.Count.ToString() + " .ymap file(s), because not all of their child .ymap files are loaded.") : "";
            if (updates.Count == 0)
            {
                MessageBox.Show("All numChildren and childLodDist values were already correct." + skipped);
                return;
            }

            var changed = updates.Keys.Select(e => e.Ymap).ToHashSet();
            if (!ProjectForm.AddYmapsForEditing(changed)) return;

            RunLocked(() =>
            {
                foreach (var (ent, update) in updates)
                {
                    ent._CEntityDef.numChildren = update.NumChildren;
                    ent._CEntityDef.childLodDist = update.ChildLodDist;
                    ent.ChildLodDist = (update.ChildLodDist > 0) ? update.ChildLodDist : (ent.LodDist * 0.5f);
                    ent.Ymap.HasChanged = true;
                    ent.Ymap.LodManagerUpdate = true;
                }
            });
            ProjectForm.ShowYmapChanges(changed);

            MessageBox.Show("Updated " + updates.Count.ToString() + " entities in " + changed.Count.ToString() + " ymap(s)." + skipped);

            RefreshHierarchy();
        }


        private void GraphView_SelectionChanged(object sender, EventArgs e)
        {
            UpdateDetails();
            UpdateButtonStates();
            SelectInWorld(GraphView.SelectedEntities);
        }

        private void SelectInWorld(YmapEntityDef[] ents)
        {
            var wf = ProjectForm?.WorldForm;
            if (wf == null) return;
            if ((ents == null) || (ents.Length == 0))
            {
                wf.SelectItem(null, false, false, false);
                return;
            }
            //notifyProject false, so node clicks don't churn the project window's panels.
            if (ents.Length == 1)
            {
                wf.SelectItem(MapSelection.FromProjectObject(wf, ents[0]), false, false, false);
            }
            else if (ents.Length <= 500) //too slow for a lot of entities
            {
                wf.SelectMulti(Array.ConvertAll(ents, e => MapSelection.FromProjectObject(wf, e)), false, false);
            }
        }

        private void GraphView_EntityActivated(object sender, EventArgs e)
        {
            var ent = GraphView.SelectedEntity;
            if (ent == null) return;
            ProjectForm?.ShowProjectItem(ent, true);
        }

        private void GraphView_LinkRequested(YmapEntityDef? child, YmapEntityDef parent)
        {
            if (child == null) return;
            if (parent == null)
            {
                UnlinkEntities(new[] { child });
            }
            else
            {
                SetParentForEntities(new[] { child }, parent);
            }
        }

        private void RefreshButton_Click(object sender, EventArgs e)
        {
            LoadAttempts = 0;
            if (PendingYmapHashes.Count > 0) ProcessPendingYmaps(); //retry the ones that didn't load in time
            RefreshHierarchy(false); //explicit refresh re-runs the layout
        }

        private void FitViewButton_Click(object sender, EventArgs e)
        {
            GraphView.FitView();
        }

        private void GotoButton_Click(object sender, EventArgs e)
        {
            var ent = SelectedEntity;
            if (ent == null) return;
            ProjectForm?.WorldForm?.GoToPosition(ent.Position, ent.BBExtent);
        }

        private void DeleteEntityButton_Click(object sender, EventArgs e)
        {
            DeleteSelectedEntity();
        }

        private void UnlinkParentButton_Click(object sender, EventArgs e)
        {
            UnlinkSelectedEntity();
        }

        private void MarkParentButton_Click(object sender, EventArgs e)
        {
            MarkedParent = SelectedEntity;
            GraphView.MarkedEntity = MarkedParent;
            UpdateButtonStates();
        }

        private void SetParentButton_Click(object sender, EventArgs e)
        {
            SetParentOfSelectedEntity();
        }

        private void RecalcButton_Click(object sender, EventArgs e)
        {
            RecalcLodValues();
        }
    }
}
