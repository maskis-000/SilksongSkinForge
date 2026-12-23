#pragma warning disable CA1416
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using AssetsTools.NET.Texture;
using Microsoft.Win32;

namespace SilksongSkinForge
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new ForgeForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "SilksongSkinForge Startup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    public sealed class ForgeForm : Form
    {
        private readonly TextBox _inputBox;
        private readonly Button _browseInputBtn;
        private readonly TextBox _outputBox;
        private readonly Button _browseOutputBtn;
        private readonly Button _startButton;
        private readonly Label _statusLabel;
        private readonly ProgressBar _progressBar;
        private readonly ListBox _logBox;

        private static readonly Regex PivotRegex = new Regex(@"@p(-?\d+)_(-?\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SuffixRegex = new Regex(@"(\s+Cln|_v\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private sealed class SpriteDefInfo
        {
            public string Name = "";
            public int TextureIndex;
            public int Flipped;
            public float MinU, MaxU, MinV, MaxV;
        }

        private sealed class SkinConversionTask
        {
            public string SkinName = "";
            public string SourceDir = "";
            public string OutputDir = "";
            public Dictionary<string, List<string>> GroupedFrames = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> SavedAtlases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public ForgeForm()
        {
            Text = "SilksongSkinForge v2.0";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 440);
            BackColor = Color.FromArgb(18, 18, 22);
            ForeColor = Color.White;

            var titleLabel = new Label
            {
                Text = "SilksongSkinForge — tk2d Atlas Packer",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 14),
                Size = new Size(520, 26)
            };

            var inLabel = new Label
            {
                Text = "Source Skin Folder (e.g. folder containing Knight, T2D, etc.):",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(190, 190, 205),
                Location = new Point(20, 48),
                Size = new Size(520, 18)
            };

            _inputBox = new TextBox
            {
                Location = new Point(20, 68),
                Size = new Size(425, 25),
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.FromArgb(30, 30, 38),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            _browseInputBtn = CreateStyledButton("Browse...", new Point(452, 67), new Size(88, 26));
            _browseInputBtn.Click += (_, _) => PickFolder(_inputBox, "Select the unpacked skin folder (containing sprite folders)");

            var outLabel = new Label
            {
                Text = "Destination Parent Folder (e.g. BepInEx\\plugins\\PerHornetSkin):",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(190, 190, 205),
                Location = new Point(20, 102),
                Size = new Size(520, 18)
            };

            _outputBox = new TextBox
            {
                Location = new Point(20, 122),
                Size = new Size(425, 25),
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.FromArgb(30, 30, 38),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            _browseOutputBtn = CreateStyledButton("Browse...", new Point(452, 121), new Size(88, 26));
            _browseOutputBtn.Click += (_, _) => PickFolder(_outputBox, "Select the destination folder");

            _startButton = CreateStyledButton("START CONVERSION", new Point(20, 160), new Size(520, 36));
            _startButton.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _startButton.BackColor = Color.FromArgb(45, 45, 58);
            _startButton.Click += async (_, _) => await OnStartClickedAsync();

            _statusLabel = new Label
            {
                Text = "Ready. Select source and destination folders, then press START.",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(200, 200, 215),
                Location = new Point(20, 206),
                Size = new Size(520, 20)
            };

            _progressBar = new ProgressBar
            {
                Location = new Point(20, 230),
                Size = new Size(520, 20),
                Style = ProgressBarStyle.Continuous,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            _logBox = new ListBox
            {
                Location = new Point(20, 260),
                Size = new Size(520, 162),
                Font = new Font("Consolas", 8.5f),
                BackColor = Color.FromArgb(12, 12, 15),
                ForeColor = Color.FromArgb(215, 225, 215),
                BorderStyle = BorderStyle.FixedSingle,
                HorizontalScrollbar = true
            };

            Controls.Add(titleLabel);
            Controls.Add(inLabel);
            Controls.Add(_inputBox);
            Controls.Add(_browseInputBtn);
            Controls.Add(outLabel);
            Controls.Add(_outputBox);
            Controls.Add(_browseOutputBtn);
            Controls.Add(_startButton);
            Controls.Add(_statusLabel);
            Controls.Add(_progressBar);
            Controls.Add(_logBox);

            PrefillDefaultPaths();
        }

        private static Button CreateStyledButton(string text, Point location, Size size)
        {
            var btn = new Button
            {
                Text = text,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Location = location,
                Size = size,
                BackColor = Color.FromArgb(36, 36, 44),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(140, 140, 160);
            return btn;
        }

        private void PrefillDefaultPaths()
        {
            string? gameDir = FindSilksongDirectory();
            if (!string.IsNullOrEmpty(gameDir))
            {
                string phDir = Path.Combine(gameDir, @"BepInEx\plugins\PerHornetSkin");
                if (Directory.Exists(phDir))
                    _outputBox.Text = phDir;
            }
        }

        private static void PickFolder(TextBox targetBox, string description)
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = description,
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };
            if (Directory.Exists(targetBox.Text))
                dlg.InitialDirectory = targetBox.Text;

            if (dlg.ShowDialog() == DialogResult.OK)
                targetBox.Text = dlg.SelectedPath;
        }

        private void UpdateUi(string status, int percent, string? logEntry = null)
        {
            if (InvokeRequired)
            {
                Invoke(() => UpdateUi(status, percent, logEntry));
                return;
            }
            _statusLabel.Text = status;
            _progressBar.Value = Math.Clamp(percent, 0, 100);
            if (!string.IsNullOrEmpty(logEntry))
            {
                _logBox.Items.Add(logEntry);
                _logBox.TopIndex = _logBox.Items.Count - 1;
            }
        }

        private void SetControlsEnabled(bool enabled)
        {
            _inputBox.Enabled = enabled;
            _browseInputBtn.Enabled = enabled;
            _outputBox.Enabled = enabled;
            _browseOutputBtn.Enabled = enabled;
            _startButton.Enabled = enabled;
            _startButton.Text = enabled ? "START CONVERSION" : "CONVERTING...";
        }

        private async Task OnStartClickedAsync()
        {
            string sourceDir = _inputBox.Text.Trim();
            string destParentDir = _outputBox.Text.Trim();

            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                MessageBox.Show("Please select a valid Source Skin folder.", "Invalid Source", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrEmpty(destParentDir))
            {
                MessageBox.Show("Please select a valid Destination folder.", "Invalid Destination", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string? gameDir = FindSilksongDirectory();
            if (string.IsNullOrEmpty(gameDir))
            {
                MessageBox.Show("Hollow Knight Silksong installation folder not found.", "Game Not Found", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _logBox.Items.Clear();
            SetControlsEnabled(false);

            try
            {
                UpdateUi("Scanning selected skin folder...", 5, $"[SCAN] Source: {sourceDir}");

                var task = await Task.Run(() => BuildSingleSkinTask(sourceDir, destParentDir));
                if (task == null)
                {
                    UpdateUi("No unpacked atlas folders or T2D files found inside the selected folder.", 0, "[WARN] Make sure you selected the folder directly containing Knight, T2D, etc.");
                    SetControlsEnabled(true);
                    return;
                }

                UpdateUi($"Found {task.GroupedFrames.Count} atlas sheets. Loading game assets...", 15, $"[INFO] Output target: {task.OutputDir}");

                string dataDir = Path.Combine(gameDir, "Hollow Knight Silksong_Data");
                int generated = await Task.Run(() => ProcessTask(dataDir, task));

                UpdateUi($"Completed! Generated {generated} atlases in '{Path.GetFileName(task.OutputDir)}'.", 100, $"[DONE] Total atlases built: {generated}");
            }
            catch (Exception ex)
            {
                UpdateUi($"Error: {ex.Message}", 0, $"[ERROR] {ex.Message}");
            }
            finally
            {
                SetControlsEnabled(true);
            }
        }

        private static string? FindSilksongDirectory()
        {
            string[] candidates =
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong",
                @"C:\Program Files\Steam\steamapps\common\Hollow Knight Silksong",
                @"D:\SteamLibrary\steamapps\common\Hollow Knight Silksong",
                @"E:\SteamLibrary\steamapps\common\Hollow Knight Silksong"
            };

            foreach (string c in candidates)
            {
                if (Directory.Exists(Path.Combine(c, "Hollow Knight Silksong_Data")))
                    return c;
            }

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                string? steamPath = key?.GetValue("SteamPath") as string;
                if (!string.IsNullOrEmpty(steamPath))
                {
                    string p = Path.Combine(steamPath.Replace('/', '\\'), @"steamapps\common\Hollow Knight Silksong");
                    if (Directory.Exists(Path.Combine(p, "Hollow Knight Silksong_Data")))
                        return p;
                }
            }
            catch { }

            return null;
        }

        private static string NormalizeCollection(string name)
        {
            return SuffixRegex.Replace(name.Trim(), "").Trim();
        }

        private static string CleanSpriteName(string name)
        {
            int atIdx = name.IndexOf('@');
            if (atIdx > 0) name = name.Substring(0, atIdx);
            return name.Replace('~', '_').Replace('-', '_').Trim();
        }

        private SkinConversionTask? BuildSingleSkinTask(string skinDir, string destParentDir)
        {
            string skinName = Path.GetFileName(skinDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrEmpty(skinName)) skinName = "ConvertedSkin";

            var grouped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(skinDir, "*.png", SearchOption.AllDirectories))
            {
                string dir1 = Path.GetDirectoryName(file) ?? "";
                string atlasFolder = Path.GetFileName(dir1);
                string colDir = Path.GetDirectoryName(dir1) ?? "";
                string colName = Path.GetFileName(colDir);

                if (!atlasFolder.StartsWith("atlas", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(colName))
                    continue;

                string key = $"{colName}/{atlasFolder}";
                if (!grouped.TryGetValue(key, out var list))
                {
                    list = new List<string>();
                    grouped[key] = list;
                }
                list.Add(file);
            }

            string t2dSource = Path.Combine(skinDir, "T2D");
            bool hasT2D = Directory.Exists(t2dSource);
            var webmFiles = Directory.GetFiles(skinDir, "*.webm", SearchOption.AllDirectories);

            if (grouped.Count == 0 && !hasT2D && webmFiles.Length == 0)
                return null;

            string outFolderName = string.Equals(Path.GetFullPath(skinDir), Path.GetFullPath(Path.Combine(destParentDir, skinName)), StringComparison.OrdinalIgnoreCase)
                ? skinName + "_converted"
                : skinName;

            string outDir = Path.Combine(destParentDir, outFolderName);
            Directory.CreateDirectory(outDir);

            foreach (string webm in webmFiles)
            {
                string dest = Path.Combine(outDir, Path.GetFileName(webm));
                File.Copy(webm, dest, true);
                UpdateUi("Copying video assets...", 8, $"[COPY] {Path.GetFileName(webm)}");
            }

            if (hasT2D)
            {
                string tex2dDest = Path.Combine(outDir, "Texture2D");
                Directory.CreateDirectory(tex2dDest);
                File.WriteAllText(Path.Combine(tex2dDest, "info.json"), "{\r\n\r\n}");
                var t2dPngs = Directory.GetFiles(t2dSource, "*.png", SearchOption.AllDirectories);
                foreach (string png in t2dPngs)
                {
                    string destPng = Path.Combine(tex2dDest, Path.GetFileName(png));
                    File.Copy(png, destPng, true);
                }
                UpdateUi("Copied Texture2D files...", 12, $"[COPY] Texture2D/{t2dPngs.Length} files transferred");
            }

            return new SkinConversionTask
            {
                SkinName = skinName,
                SourceDir = skinDir,
                OutputDir = outDir,
                GroupedFrames = grouped
            };
        }

        private int ProcessTask(string dataDir, SkinConversionTask task)
        {
            var manager = new AssetsManager();
            using Stream? tpkStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("classdata.tpk");
            if (tpkStream != null)
            {
                manager.LoadClassPackage(tpkStream);
            }
            else
            {
                string exeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
                string diskTpk = Path.Combine(exeDir, "classdata.tpk");
                if (File.Exists(diskTpk)) manager.LoadClassPackage(diskTpk);
            }

            var loadedInstances = new List<AssetsFileInstance>();
            var assetFiles = Directory.GetFiles(dataDir, "*.assets", SearchOption.TopDirectoryOnly)
                .Concat(Directory.GetFiles(dataDir, "level*", SearchOption.TopDirectoryOnly).Where(f => !f.EndsWith(".resS") && !f.EndsWith(".resource")))
                .ToList();

            foreach (string af in assetFiles)
            {
                try { loadedInstances.Add(manager.LoadAssetsFile(af, true)); }
                catch { }
            }

            string streamingDir = Path.Combine(dataDir, "StreamingAssets");
            if (Directory.Exists(streamingDir))
            {
                var bundles = Directory.GetFiles(streamingDir, "*.bundle", SearchOption.AllDirectories);
                for (int b = 0; b < bundles.Length; b++)
                {
                    if (b % 40 == 0)
                    {
                        int pct = 15 + (int)((b / (float)bundles.Length) * 35);
                        UpdateUi($"Indexing game bundles ({b}/{bundles.Length})...", pct);
                    }
                    try
                    {
                        var bunInst = manager.LoadBundleFile(bundles[b], true);
                        int count = bunInst.file.BlockAndDirInfo.DirectoryInfos.Count;
                        for (int i = 0; i < count; i++)
                        {
                            try
                            {
                                var inst = manager.LoadAssetsFileFromBundle(bunInst, i, true);
                                if (inst != null) loadedInstances.Add(inst);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }

            if (loadedInstances.Count > 0)
                manager.LoadClassDatabaseFromPackage(loadedInstances[0].file.Metadata.UnityVersion);

            int totalTargetAtlases = task.GroupedFrames.Count;
            int currentSaved = 0;

            foreach (var inst in loadedInstances)
            {
                foreach (var info in inst.file.AssetInfos)
                {
                    if (info.TypeId != (int)AssetClassID.MonoBehaviour)
                        continue;

                    AssetTypeValueField baseField;
                    try { baseField = manager.GetBaseField(inst, info); }
                    catch { continue; }

                    if (baseField == null || baseField["spriteDefinitions"].IsDummy)
                        continue;

                    string colName = baseField["spriteCollectionName"].AsString;
                    if (string.IsNullOrEmpty(colName))
                        colName = baseField["m_Name"].AsString;
                    if (string.IsNullOrEmpty(colName))
                        continue;

                    string normCol = NormalizeCollection(colName);

                    var matchingKeys = task.GroupedFrames.Keys
                        .Where(k =>
                        {
                            if (task.SavedAtlases.Contains(k)) return false;
                            string targetCol = k.Split('/')[0];
                            return string.Equals(targetCol, colName, StringComparison.OrdinalIgnoreCase)
                                || string.Equals(NormalizeCollection(targetCol), normCol, StringComparison.OrdinalIgnoreCase);
                        })
                        .ToList();

                    if (matchingKeys.Count > 0)
                    {
                        ProcessCollection(manager, inst, baseField, matchingKeys, task, (savedKey, count) =>
                        {
                            currentSaved++;
                            int pct = totalTargetAtlases > 0
                                ? 50 + (int)((currentSaved / (float)totalTargetAtlases) * 49)
                                : 98;
                            UpdateUi($"Packing {savedKey}...", pct, $"[OK] {savedKey}.png ({count} sprites packed)");
                        });
                    }
                }
            }

            return currentSaved;
        }

        private static (AssetsFileInstance file, AssetTypeValueField field)? ExtractTexFromMaterial(AssetsManager manager, AssetsFileInstance inst, AssetTypeValueField matPtr)
        {
            var matExt = manager.GetExtAsset(inst, matPtr);
            if (matExt.baseField == null) return null;
            var texEnvs = matExt.baseField["m_SavedProperties"]["m_TexEnvs"]["Array"];
            if (texEnvs.IsDummy) return null;
            foreach (var pair in texEnvs.Children)
            {
                if (pair["first"].AsString == "_MainTex")
                {
                    var tExt = manager.GetExtAsset(matExt.file, pair["second"]["m_Texture"]);
                    if (tExt.baseField != null) return (tExt.file, tExt.baseField);
                }
            }
            return null;
        }

        private static void ProcessCollection(
            AssetsManager manager,
            AssetsFileInstance inst,
            AssetTypeValueField colField,
            List<string> matchingKeys,
            SkinConversionTask task,
            Action<string, int> onAtlasSaved)
        {
            var texList = new List<(AssetsFileInstance file, AssetTypeValueField field, int matId, string name)>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void RegisterTex(AssetsFileInstance fInst, AssetTypeValueField tf, int matId)
            {
                string tName = tf["m_Name"].AsString ?? "";
                string uniqueKey = $"{fInst.name}_{tName}_{matId}";
                if (!seenPaths.Add(uniqueKey)) return;
                texList.Add((fInst, tf, matId, tName));
            }

            var texturesArr = colField["textures"]["Array"];
            if (!texturesArr.IsDummy && texturesArr.Children.Count > 0)
            {
                for (int i = 0; i < texturesArr.Children.Count; i++)
                {
                    var ext = manager.GetExtAsset(inst, texturesArr.Children[i]);
                    if (ext.baseField != null) RegisterTex(ext.file, ext.baseField, i);
                }
            }

            var matsArr = colField["materials"]["Array"];
            if (!matsArr.IsDummy && matsArr.Children.Count > 0)
            {
                for (int i = 0; i < matsArr.Children.Count; i++)
                {
                    var tex = ExtractTexFromMaterial(manager, inst, matsArr.Children[i]);
                    if (tex.HasValue) RegisterTex(tex.Value.file, tex.Value.field, i);
                }
            }

            var defs = new List<SpriteDefInfo>();
            var defsArr = colField["spriteDefinitions"]["Array"];
            foreach (var d in defsArr.Children)
            {
                string sName = d["name"].AsString;
                if (string.IsNullOrEmpty(sName)) continue;

                int matId = d["materialId"].AsInt;
                int flipped = d["flipped"].AsInt;
                if (!d["material"].IsDummy)
                {
                    var tex = ExtractTexFromMaterial(manager, inst, d["material"]);
                    if (tex.HasValue) RegisterTex(tex.Value.file, tex.Value.field, matId);
                }

                var uvsArr = d["uvs"]["Array"];
                if (uvsArr.IsDummy || uvsArr.Children.Count < 4) continue;

                float minU = 1f, maxU = 0f, minV = 1f, maxV = 0f;
                foreach (var uv in uvsArr.Children)
                {
                    float u = uv["x"].AsFloat;
                    float v = uv["y"].AsFloat;
                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                    if (v < minV) minV = v;
                    if (v > maxV) maxV = v;
                }

                defs.Add(new SpriteDefInfo
                {
                    Name = sName,
                    TextureIndex = matId,
                    Flipped = flipped,
                    MinU = minU,
                    MaxU = maxU,
                    MinV = minV,
                    MaxV = maxV
                });
            }

            foreach (string key in matchingKeys)
            {
                if (task.SavedAtlases.Contains(key)) continue;

                string[] parts = key.Split('/');
                string targetColFolder = parts[0];
                string atlasName = parts[1];
                int atlasNum = 0;
                int.TryParse(atlasName.Substring(5), out atlasNum);

                var texPair = texList.FirstOrDefault(x => string.Equals(x.name, atlasName, StringComparison.OrdinalIgnoreCase) || x.name.EndsWith(atlasName, StringComparison.OrdinalIgnoreCase));
                if (texPair.field == null && atlasNum >= 0 && atlasNum < texList.Count)
                    texPair = texList[atlasNum];
                if (texPair.field == null) continue;

                var (texInst, tf, targetMatId, _) = texPair;
                var texFile = TextureFile.ReadTextureFile(tf);
                int w = texFile.m_Width;
                int h = texFile.m_Height;

                using var atlasBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                byte[] encodedBytes = texFile.FillPictureData(texInst);
                byte[] rawBytes = texFile.DecodeTextureRaw(encodedBytes, true);

                if (rawBytes != null && rawBytes.Length >= w * h * 4)
                {
                    byte[] bgra = new byte[w * h * 4];
                    int stride = w * 4;
                    for (int y = 0; y < h; y++)
                    {
                        int srcRow = (h - 1 - y) * stride;
                        int dstRow = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int s = srcRow + x * 4;
                            int d = dstRow + x * 4;
                            bgra[d + 0] = rawBytes[s + 2];
                            bgra[d + 1] = rawBytes[s + 1];
                            bgra[d + 2] = rawBytes[s + 0];
                            bgra[d + 3] = rawBytes[s + 3];
                        }
                    }

                    var bmpData = atlasBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    Marshal.Copy(bgra, 0, bmpData.Scan0, bgra.Length);
                    atlasBmp.UnlockBits(bmpData);
                }

                var fileMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string f in task.GroupedFrames[key])
                {
                    string raw = Path.GetFileNameWithoutExtension(f);
                    fileMap[raw] = f;
                    fileMap[CleanSpriteName(raw)] = f;
                }

                var writtenRects = new HashSet<string>();
                int patchedCount = 0;

                foreach (var def in defs)
                {
                    if (def.TextureIndex != targetMatId) continue;
                    string clean = CleanSpriteName(def.Name);
                    if (!fileMap.TryGetValue(def.Name, out string? pngPath) && !fileMap.TryGetValue(clean, out pngPath))
                        continue;
                    if (string.IsNullOrEmpty(pngPath)) continue;

                    string uvKey = $"{def.MinU:F6}_{def.MinV:F6}_{def.MaxU:F6}_{def.MaxV:F6}";
                    if (!writtenRects.Add(uvKey)) continue;

                    int rectX = (int)Math.Round(def.MinU * w);
                    int rectX2 = (int)Math.Round(def.MaxU * w);
                    int rectY = (int)Math.Round((1f - def.MaxV) * h);
                    int rectY2 = (int)Math.Round((1f - def.MinV) * h);
                    int rectW = rectX2 - rectX;
                    int rectH = rectY2 - rectY;
                    if (rectW <= 0 || rectH <= 0) continue;

                    for (int py = Math.Max(0, rectY); py < Math.Min(h, rectY2); py++)
                        for (int px = Math.Max(0, rectX); px < Math.Min(w, rectX2); px++)
                            atlasBmp.SetPixel(px, py, Color.Transparent);

                    bool swapped = (def.Flipped == 1 || def.Flipped == 2);
                    int unrotW = swapped ? rectH : rectW;
                    int unrotH = swapped ? rectW : rectH;

                    int padX = 0, padY = 0;
                    Match m = PivotRegex.Match(Path.GetFileNameWithoutExtension(pngPath));
                    if (m.Success)
                    {
                        int.TryParse(m.Groups[1].Value, out padX);
                        int.TryParse(m.Groups[2].Value, out padY);
                    }

                    using var frameBmp = new Bitmap(pngPath);
                    int offsetX = (frameBmp.Width > unrotW) ? Math.Clamp(padX, 0, frameBmp.Width - unrotW) : 0;
                    int offsetY = (frameBmp.Height > unrotH) ? Math.Clamp(frameBmp.Height - padY - unrotH, 0, frameBmp.Height - unrotH) : 0;

                    for (int uy = 0; uy < unrotH; uy++)
                    {
                        int srcY = offsetY + uy;
                        if (srcY < 0 || srcY >= frameBmp.Height) continue;

                        for (int ux = 0; ux < unrotW; ux++)
                        {
                            int srcX = offsetX + ux;
                            if (srcX < 0 || srcX >= frameBmp.Width) continue;

                            int dx, dy;
                            if (def.Flipped == 1)
                            {
                                dx = rectW - 1 - uy;
                                dy = ux;
                            }
                            else if (def.Flipped == 2)
                            {
                                dx = uy;
                                dy = rectH - 1 - ux;
                            }
                            else
                            {
                                dx = ux;
                                dy = uy;
                            }

                            int px = rectX + dx;
                            int py = rectY + dy;
                            if (px >= 0 && px < w && py >= 0 && py < h)
                                atlasBmp.SetPixel(px, py, frameBmp.GetPixel(srcX, srcY));
                        }
                    }
                    patchedCount++;
                }

                if (patchedCount > 0)
                {
                    string outColDir = Path.Combine(task.OutputDir, targetColFolder);
                    Directory.CreateDirectory(outColDir);
                    File.WriteAllText(Path.Combine(outColDir, "info.json"), "{\r\n\r\n}");
                    string outPath = Path.Combine(outColDir, atlasName + ".png");
                    atlasBmp.Save(outPath, ImageFormat.Png);
                    task.SavedAtlases.Add(key);
                    onAtlasSaved(key, patchedCount);
                }
            }
        }
    }
}




