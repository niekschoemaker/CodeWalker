using CodeWalker.GameFiles;
using CodeWalker.World;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodeWalker.Project.Panels
{
    public partial class GenerateNavMeshPanel : ProjectPanel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ProjectForm ProjectForm { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ProjectFile CurrentProjectFile { get; set; }

        private CancellationTokenSource cancellation;

        public GenerateNavMeshPanel(ProjectForm projectForm)
        {
            ProjectForm = projectForm;
            InitializeComponent();
            Tag = "GenerateNavMeshPanel";

            if (ProjectForm?.WorldForm == null)
            {
                //could happen in some other startup mode - world form is required for this..
                GenerateButton.Enabled = false;
                ViewAreaButton.Enabled = false;
                UpdateStatus("Unable to generate - World View not available!");
            }
        }

        public void SetProject(ProjectFile project)
        {
            CurrentProjectFile = project;
        }

        private void ViewAreaButton_Click(object sender, EventArgs e)
        {
            var grid = ProjectForm?.WorldForm?.Space?.NavGrid;
            if (grid == null) return;
            var cell = grid.GetCell(ProjectForm.WorldForm.GetCameraPosition());
            var min = grid.GetCellMin(cell);
            var max = grid.GetCellMax(cell);
            MinTextBox.Text = FloatUtil.GetVector2String(new Vector2(min.X, min.Y));
            MaxTextBox.Text = FloatUtil.GetVector2String(new Vector2(max.X, max.Y));
        }

        private void CancelGenerateButton_Click(object sender, EventArgs e)
        {
            CancelGenerateButton.Enabled = false;
            cancellation?.Cancel();
        }

        private async void GenerateButton_Click(object sender, EventArgs e)
        {
            var worldForm = ProjectForm?.WorldForm;
            var space = worldForm?.Space;
            var gameFileCache = worldForm?.GameFileCache;
            if (space?.NavGrid == null || !space.Inited || gameFileCache == null || !gameFileCache.IsInited)
            {
                MessageBox.Show("Please wait until the world view has finished loading.");
                return;
            }

            var min = FloatUtil.ParseVector2String(MinTextBox.Text);
            var max = FloatUtil.ParseVector2String(MaxTextBox.Text);
            if (Math.Abs(max.X - min.X) < 0.1f || Math.Abs(max.Y - min.Y) < 0.1f)
            {
                MessageBox.Show("Unable to generate - No valid area was specified!\nMake sure Min and Max form a box around the area you want to generate the nav meshes for.");
                return;
            }
            var low = Vector2.Min(min, max);
            var high = Vector2.Max(min, max);
            if (low.X < -6000 || low.Y < -6000 || high.X > 9000 || high.Y > 9000)
            {
                MessageBox.Show("Unable to generate - nav meshes can only be between -6000 and 9000 (X and Y).");
                return;
            }

            var project = ProjectForm.CurrentProjectFile;
            if (string.IsNullOrEmpty(project?.Filepath))
            {
                MessageBox.Show("Please save the current project first. Generated nav meshes will be placed in the project folder.");
                return;
            }

            var cells = NavMeshGenerator.GetCells(space.NavGrid, min, max);
            if (cells.Count > 100 && MessageBox.Show($"This generates {cells.Count} nav meshes, which can take a while. Do you want to continue?", "Generate nav meshes", MessageBoxButtons.YesNo) != DialogResult.Yes)
            {
                return;
            }

            var options = new NavMeshOptions
            {
                CellSize = (float)CellSizeUpDown.Value,
                MaxStep = (float)MaxStepUpDown.Value,
                AgentRadius = (float)RadiusUpDown.Value,
                SteepSlope = (float)SteepSlopeUpDown.Value,
                MaxSlope = Math.Max((float)MaxSlopeUpDown.Value, (float)SteepSlopeUpDown.Value),
                HeightError = (float)HeightErrorUpDown.Value,
                MinIslandArea = (float)MinAreaUpDown.Value,
            };

            GenerateButton.Enabled = false;
            CancelGenerateButton.Enabled = true;
            cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            try
            {
                UpdateStatus("Loading collision...");
                var loader = new NavMeshCollisionLoader(space, gameFileCache, worldForm.Water);
                foreach (var file in GetProjectFiles(project)) loader.AddProjectFile(file);

                //the ones in the project are copied, as the world view can be using them
                var projectYnvs = project.YnvFiles.Where(ynv => ynv.Loaded && ynv.Nav != null).GroupBy(ynv => ynv.AreaID).ToDictionary(group => group.Key, group => group.Last().Save());
                var projectYnds = project.YndFiles.Where(ynd => ynd.Loaded).ToList();

                var (files, stats, errors) = await Task.Run(() =>
                {
                    var existing = new Dictionary<int, YnvFile>();
                    YnvFile GetExisting(SpaceNavGridCell cell)
                    {
                        if (existing.TryGetValue(cell.ID, out var ynv)) return ynv;
                        if (projectYnvs.TryGetValue(cell.ID, out var data))
                        {
                            ynv = new YnvFile();
                            ynv.Load(data);
                            ynv.Name = GetName(cell);
                        }
                        else if (cell.YnvEntry != null)
                        {
                            ynv = gameFileCache.RpfMan.GetFile<YnvFile>(cell.YnvEntry);
                        }
                        existing[cell.ID] = ynv;
                        return ynv;
                    }

                    var projectAreas = projectYnds.Select(ynd => ynd.AreaID).ToHashSet();
                    var roads = new NavMeshRoads(space.NodeGrid.Cells.Cast<SpaceNodeGridCell>().Select(cell => cell.Ynd).Where(ynd => ynd != null && !projectAreas.Contains(ynd.AreaID)).Concat(projectYnds));
                    var generator = new NavMeshGenerator(space.NavGrid, options) { IsRoad = roads.IsRoad };
                    var result = generator.Generate(cells, loader.GetCollision, GetExisting, UpdateStatus, token);
                    var data = result.Generated.Concat(result.ChangedNeighbours).Select(ynv => (
                        $"{GetName(space.NavGrid.GetCell(ynv.AreaID))}.ynv", ynv.Save())).ToList();
                    return (data, $"{result.Generated.Count} nav meshes with {result.PolygonCount} polygons, and {result.ChangedNeighbours.Count} neighbours joined to them", loader.Errors.ToList());
                }, token);

                if (files.Count == 0)
                {
                    UpdateStatus("No walkable ground was found in this area.");
                    return;
                }

                var folder = project.GetFullFilePath("navmeshes");
                var overwritten = files.Count(file => File.Exists(Path.Combine(folder, file.Item1)));
                if (overwritten > 0 && MessageBox.Show($"{overwritten} of the {files.Count} files already exist in {folder}. Do you want to overwrite them?", "Generate nav meshes", MessageBoxButtons.YesNo) != DialogResult.Yes)
                {
                    UpdateStatus("Cancelled, nothing was saved.");
                    return;
                }

                Directory.CreateDirectory(folder);
                var ynvs = new List<YnvFile>();
                foreach (var (name, data) in files)
                {
                    var path = Path.Combine(folder, name);
                    File.WriteAllBytes(path, data);
                    var ynv = new YnvFile { FilePath = path, RpfFileEntry = new RpfResourceFileEntry { Name = name } };
                    ynv.Load(data);
                    ynv.FilePath = path;
                    ynv.Name = name;
                    ynvs.Add(ynv);
                }
                ProjectForm.AddSavedYnvsToProject(ynvs);

                UpdateStatus(
                    $"Saved {stats}.{((errors.Count > 0) ? $"\n{errors.Count} files with collision couldn't be loaded: {string.Join(", ", errors.Take(5))}" : string.Empty)}");
            }
            catch (OperationCanceledException)
            {
                UpdateStatus("Cancelled, nothing was saved.");
            }
            catch (Exception ex)
            {
                UpdateStatus($"Unable to generate: {((ex as AggregateException)?.InnerException ?? ex).Message}");
            }
            finally
            {
                cancellation.Dispose();
                cancellation = null;
                if (!IsDisposed)
                {
                    GenerateButton.Enabled = true;
                    CancelGenerateButton.Enabled = false;
                }
            }
        }

        private static string GetName(SpaceNavGridCell cell) => $"navmesh[{cell.FileX}][{cell.FileY}]";

        private static List<GameFile> GetProjectFiles(ProjectFile project)
        {
            var files = new List<GameFile>();
            files.AddRange(project.YbnFiles);
            files.AddRange(project.YmapFiles);
            files.AddRange(project.YdrFiles);
            files.AddRange(project.YddFiles);
            files.AddRange(project.YftFiles);
            return files;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            cancellation?.Cancel();
            base.OnFormClosed(e);
        }

        private void UpdateStatus(string text)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired)
                {
                    BeginInvoke(() => { UpdateStatus(text); });
                }
                else
                {
                    StatusLabel.Text = text;
                }
            }
            catch { }
        }
    }
}
