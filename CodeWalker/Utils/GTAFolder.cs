using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Forms;
using CodeWalker.Properties;
using Microsoft.Win32;
using CodeWalker.GameFiles;
using CodeWalker.Utils;

namespace CodeWalker
{
    public static class GTAFolder
    {
        public static string CurrentGTAFolder { get; private set; } = Settings.Default.GTAFolder;
        public static bool IsGen9 { get; private set; } = Settings.Default.GTAGen9;

        /// <summary>
        /// RPF9 archives are being viewed. Only the RPF Explorer can do that, so other programs keep using
        /// the GTA V folder, which is saved separately.
        /// </summary>
        public static bool IsRpf9 { get; private set; }
        public static bool AllowRpf9 { get; private set; }

        /// <summary>Lets the user choose a RPF9 folder, and goes back to it if that was used the last time.</summary>
        public static void EnableRpf9()
        {
            AllowRpf9 = true;
            var folder = Settings.Default.Rpf9Folder;
            if (Settings.Default.UseRpf9 && ValidateRpf9Folder(folder, out _))
            {
                CurrentGTAFolder = folder;
                IsGen9 = false;
                IsRpf9 = true;
            }
        }

        public static bool ValidateRpf9Folder(string folder, out string failReason)
        {
            failReason = "";
            if (string.IsNullOrWhiteSpace(folder))
            {
                failReason = "No folder specified";
                return false;
            }
            if (!Directory.Exists(folder))
            {
                failReason = $"Folder \"{folder}\" does not exist";
                return false;
            }
            try
            {
                Span<byte> magic = stackalloc byte[4];
                foreach (var file in Directory.EnumerateFiles(folder, "*.rpf"))
                {
                    using var fs = File.OpenRead(file);
                    if (fs.ReadAtLeast(magic, 4, false) == 4 && Rpf9Archive.IsRpf9(BitConverter.ToUInt32(magic))) return true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failReason = ex.Message;
                return false;
            }
            failReason = $"No RPF9 .rpf archives in folder \"{folder}\"";
            return false;
        }

        /// <summary>A file with the keys of RPF9 (starts with G6KY), instead of an exe to find them in.</summary>
        public static bool IsRpf9KeyFile(string path)
        {
            using var fs = File.OpenRead(path);
            Span<byte> magic = stackalloc byte[4];
            return fs.ReadAtLeast(magic, 4, false) == 4 && magic.SequenceEqual("G6KY"u8);
        }

        /// <summary>
        /// Where to get the keys of RPF9 from: the file that was chosen, a key file next to the program, or the exe
        /// in the game folder. Null if there is none.
        /// </summary>
        public static string FindRpf9Keys()
        {
            string[] files =
            [
                Settings.Default.Rpf9Keys,
                Path.Combine(AppContext.BaseDirectory, Rpf9Keys.KeyFileName),
                Path.Combine(CurrentGTAFolder, "eboot.bin"),
                Path.Combine(CurrentGTAFolder, "game_scarlett_master.exe"),
            ];
            return files.FirstOrDefault(File.Exists);
        }

        public static void SetRpf9Keys(string path)
        {
            Settings.Default.Rpf9Keys = path;
            Settings.Default.Save();
        }

        public static bool IsGen9Folder(string folder)
        {
            return File.Exists(folder + @"\gta5_enhanced.exe");
        }

        public static bool ValidateGTAFolder(string folder, bool gen9, out string failReason)
        {
            failReason = "";

            if(string.IsNullOrWhiteSpace(folder))
            {
                failReason = "No folder specified";
                return false;
            }

            if(!Directory.Exists(folder))
            {
                failReason = $"Folder \"{folder}\" does not exist";
                return false;
            }

            if (gen9)
            {
                if (!File.Exists(folder + @"\gta5_enhanced.exe"))
                {
                    failReason = $"GTA5_Enhanced.exe not found in folder \"{folder}\"";
                    return false;
                }
            }
            else
            {
                if(!File.Exists(folder + @"\gta5.exe"))
                {
                    failReason = $"GTA5.exe not found in folder \"{folder}\"";
                    return false;
                }
            }

            return true;
        }

        public static bool ValidateGTAFolder(string folder, bool gen9) => ValidateGTAFolder(folder, gen9, out string reason);

        public static bool IsCurrentGTAFolderValid() => IsRpf9 ? ValidateRpf9Folder(CurrentGTAFolder, out _) : ValidateGTAFolder(CurrentGTAFolder, IsGen9);

        public static bool UpdateGTAFolder(bool useCurrentIfValid = false, bool autoDetect = true)
        {
            if (useCurrentIfValid && IsCurrentGTAFolderValid())
            {
                return true;
            }

            var gen9 = IsGen9;
            var rpf9 = IsRpf9;
            string origFolder = CurrentGTAFolder;
            string folder = CurrentGTAFolder;
            SelectFolderForm f = new SelectFolderForm();

            if (autoDetect)
            {
                string autoFolder = AutoDetectFolder(out string source);
                if (autoFolder != null && MessageBox.Show($"Auto-detected game folder \"{autoFolder}\" from {source}.\n\nContinue with auto-detected folder?", "Auto-detected game folder", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) == DialogResult.Yes)
                {
                    f.SelectedFolder = autoFolder;
                    f.IsGen9 = IsGen9Folder(autoFolder);
                    f.IsRpf9 = false;
                }
            }

            f.ShowDialog();
            if (f.Result == DialogResult.Cancel)
            {
                return false;
            }
            if (f.Result == DialogResult.OK && Directory.Exists(f.SelectedFolder))
            {
                folder = f.SelectedFolder;
                gen9 = f.IsGen9;
                rpf9 = f.IsRpf9;
                if (rpf9) Settings.Default.Rpf9Keys = f.Rpf9Keys;
            }

            string failReason;
            if (rpf9 ? ValidateRpf9Folder(folder, out failReason) : ValidateGTAFolder(folder, gen9, out failReason))
            {
                if (rpf9) SetRpf9Folder(folder);
                else SetGTAFolder(folder, gen9);
                if (folder != origFolder)
                {
                    MessageBox.Show($"Successfully changed GTA Folder to \"{folder}\"", "Set GTA Folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return true;
            }
            else
            {
                var tryAgain = MessageBox.Show($"Folder \"{folder}\" is not a valid GTA folder:\n\n{failReason}\n\nDo you want to try choosing a different folder?", "Unable to set GTA Folder", MessageBoxButtons.RetryCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
                if (tryAgain == DialogResult.Retry)
                {
                    return UpdateGTAFolder(false);
                }
                else
                {
                    return false;
                }
            }
        }

        private static void SetRpf9Folder(string folder)
        {
            CurrentGTAFolder = folder;
            IsGen9 = false;
            IsRpf9 = true;
            Settings.Default.Rpf9Folder = folder;
            Settings.Default.UseRpf9 = true;
            Settings.Default.Save();
        }

        public static bool SetGTAFolder(string folder, bool gen9)
        {
            if(ValidateGTAFolder(folder, gen9))
            {
                CurrentGTAFolder = folder;
                IsGen9 = gen9;
                IsRpf9 = false;
                if (AllowRpf9) Settings.Default.UseRpf9 = false;
                Settings.Default.GTAFolder = folder;
                Settings.Default.GTAGen9 = gen9;
                Settings.Default.Save();
                return true;
            }

            return false;
        }

        public static string GetCurrentGTAFolderWithTrailingSlash() =>CurrentGTAFolder.EndsWith(@"\") ? CurrentGTAFolder : CurrentGTAFolder + @"\";

        public static bool AutoDetectFolder(out Dictionary<string, string> matches)
        {
            matches = new Dictionary<string, string>();

            if(ValidateGTAFolder(CurrentGTAFolder, IsGen9))
            {
                matches.Add("Current CodeWalker Folder", CurrentGTAFolder);
            }

            RegistryKey baseKey32 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            string steamPathValue = baseKey32.OpenSubKey(@"Software\Rockstar Games\GTAV")?.GetValue("InstallFolderSteam") as string;
            string retailPathValue = baseKey32.OpenSubKey(@"Software\Rockstar Games\Grand Theft Auto V")?.GetValue("InstallFolder") as string;
            string oivPathValue = Registry.CurrentUser.OpenSubKey(@"Software\NewTechnologyStudio\OpenIV.exe\BrowseForFolder")?.GetValue("game_path_Five_pc") as string;

            if(steamPathValue?.EndsWith("\\GTAV") == true)
            {
                steamPathValue = steamPathValue.Substring(0, steamPathValue.LastIndexOf("\\GTAV"));
            }

            if(ValidateGTAFolder(steamPathValue, false))
            {
                matches.Add("Steam", steamPathValue);
            }

            if(ValidateGTAFolder(retailPathValue, false))
            {
                matches.Add("Retail", retailPathValue);
            }

            if(ValidateGTAFolder(oivPathValue, false))
            {
                matches.Add("OpenIV", oivPathValue);
            }

            return matches.Count > 0;
        }

        public static string AutoDetectFolder(out string source)
        {
            source = null;

            if(AutoDetectFolder(out Dictionary<string, string> matches))
            {
                var match = matches.First();
                source = match.Key;
                return match.Value;
            }

            return null;
        }

        public static string AutoDetectFolder() => AutoDetectFolder(out string _);

        public static void UpdateSettings()
        {
            if (string.IsNullOrEmpty(Settings.Default.Key) && (GTA5Keys.PC_AES_KEY != null))
            {
                Settings.Default.Key = Convert.ToBase64String(GTA5Keys.PC_AES_KEY);
                Settings.Default.Save();
            }
        }

        public static string GetEnhancedFormTitle(string t)
        {
            return t + " (GTAV Enhanced)";
        }
        public static void UpdateEnhancedFormTitle(Form form)
        {
            if (IsRpf9) form.Text += " (RPF9)";
            else if (IsGen9) form.Text = GetEnhancedFormTitle(form.Text);
        }
    }
}
