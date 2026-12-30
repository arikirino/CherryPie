using Dalamud.Logging;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using CherryPie.Helpers;
using CherryPie.Models;
using CherryPie.Models.Elements;

namespace CherryPie.Config
{
    public class Settings
    {
        public List<Ring> Rings = new List<Ring>();

        public bool AppearAtCursor = true;
        public bool GridCenterAtCursor = false;
        public Vector2 CenterPositionOffset = Vector2.Zero;
        public bool AutoCenterCursor = false;

        public bool UseCustomFont = true;
        public FontSourceMode FontSource = FontSourceMode.Expressway;
        public string SystemFontFile = "";
        public string CustomFontPath = "";
        public int FontSize = 18;
        public Vector4 TextColor = new Vector4(1f, 1f, 1f, 1f);
        public Vector4 TextOutlineColor = new Vector4(0f, 0f, 0f, 1f);
        public int TextOutlineThickness = 1;

        public bool DrawRingBackground = true;

        // Grid (Dropdown) menu appearance
        public Vector4 GridBgColor = new Vector4(0.075f, 0.063f, 0.106f, 0.92f);
        public Vector4 GridBorderColor = new Vector4(0.706f, 0.612f, 1f, 0.45f);
        public bool GridUseRingColorForBorder = true;
        public float GridBorderThickness = 1.25f;
        public float GridCornerRadius = 10f;
        public float GridOuterPadding = 12f;
        public bool GridDrawShadow = true;
        public bool GridShowNestedHeader = true;
        public string GridBackgroundImagePath = "";
        public float GridBackgroundImageAlpha = 0.6f;

        public RingAnimationType AnimationType = RingAnimationType.Pop;
        public RingEasingType AnimationEasing = RingEasingType.CubicOut;
        public float AnimationDuration = 0.16f;

        public bool AnimateIconSizes = true;
        public float HoverScale = 1.35f;

        public bool ShowCooldowns = true;
        public bool ShowRemainingItemCount = true;

        public bool KeybindPassthrough = false;
        public bool EnableQuickSettings = true;
        public bool EnableEscapeKeybind = true;

        public ItemBorder GlobalBorderSettings = ItemBorder.Default();

        public void AddRing(Ring ring)
        {
            if (ring.KeyBind.Key != 0 && HasConflictingKeyBind(ring))
            {
                ring.KeyBind.Reset();
            }

            Rings.Add(ring);

            WotsitHelper.Instance?.Update();
        }

        private bool HasConflictingKeyBind(Ring candidate)
        {
            foreach (Ring existing in Rings)
            {
                if (existing == candidate) continue;
                if (!existing.KeyBind.Equals(candidate.KeyBind)) continue;

                if (candidate.KeyBind.IsGlobal || existing.KeyBind.IsGlobal)
                    return true;

                if (candidate.KeyBind.Jobs.Overlaps(existing.KeyBind.Jobs))
                    return true;
            }
            return false;
        }

        public void ValidateKeyBind(Ring prioritizedRing)
        {
            foreach (Ring ring in Rings)
            {
                if (ring == prioritizedRing) continue;

                if (ring.KeyBind.Equals(prioritizedRing.KeyBind))
                {
                    if (prioritizedRing.KeyBind.IsGlobal || ring.KeyBind.IsGlobal)
                    {
                        ring.KeyBind.Reset();
                    }
                    else
                    {
                        HashSet<uint> tmp = new HashSet<uint>(prioritizedRing.KeyBind.Jobs);
                        tmp.IntersectWith(ring.KeyBind.Jobs);

                        if (tmp.Count > 0)
                        {
                            ring.KeyBind.Reset();
                        }
                    }
                }
            }
        }

        #region load / save
        private static string JsonPath = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "Settings.json");
        public static Settings Load()
        {
            string path = JsonPath;
            Settings? settings = null;

            try
            {
                if (File.Exists(path))
                {
                    string jsonString = File.ReadAllText(path);
                    settings = JsonConvert.DeserializeObject<Settings>(jsonString);
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.Error("Error reading settings file: " + e.Message);
            }

            if (settings == null)
            {
                settings = new Settings();
                Save(settings);
            }

            return settings;
        }

        public static string GetDefaultTPieSettingsPath()
        {
            string configDir = Plugin.PluginInterface.GetPluginConfigDirectory();
            string? parent = Directory.GetParent(configDir)?.FullName;
            return parent != null ? Path.Combine(parent, "TPie", "Settings.json") : "";
        }

        public static (bool Success, string Message) ImportFromTPie(string path, bool replaceAll)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return (false, "Can't find TPie Settings.json at that path.");
            }

            try
            {
                string jsonString = File.ReadAllText(path);
                Settings? imported = JsonConvert.DeserializeObject<Settings>(jsonString);
                if (imported == null)
                {
                    return (false, "Couldn't read TPie settings file.");
                }

                Settings current = Plugin.Settings;
                int count = imported.Rings?.Count ?? 0;

                if (replaceAll)
                {
                    int prevFontSize = current.FontSize;

                    current.AppearAtCursor = imported.AppearAtCursor;
                    current.CenterPositionOffset = imported.CenterPositionOffset;
                    current.AutoCenterCursor = imported.AutoCenterCursor;
                    current.UseCustomFont = imported.UseCustomFont;
                    current.FontSize = imported.FontSize;
                    current.DrawRingBackground = imported.DrawRingBackground;
                    current.AnimateIconSizes = imported.AnimateIconSizes;
                    current.ShowCooldowns = imported.ShowCooldowns;
                    current.ShowRemainingItemCount = imported.ShowRemainingItemCount;
                    current.KeybindPassthrough = imported.KeybindPassthrough;
                    current.EnableQuickSettings = imported.EnableQuickSettings;
                    current.EnableEscapeKeybind = imported.EnableEscapeKeybind;
                    current.GlobalBorderSettings = imported.GlobalBorderSettings ?? ItemBorder.Default();
                    current.Rings = imported.Rings ?? new List<Ring>();

                    if (current.FontSize != prevFontSize)
                    {
                        FontsHelper.LoadFont();
                    }
                }
                else if (imported.Rings != null)
                {
                    foreach (Ring ring in imported.Rings)
                    {
                        current.AddRing(ring);
                    }
                }

                Save(current);
                WotsitHelper.Instance?.Update();
                return (true, replaceAll
                    ? $"Imported settings and {count} ring(s) from TPie."
                    : $"Merged {count} ring(s) from TPie.");
            }
            catch (Exception e)
            {
                Plugin.Logger.Error("Error importing TPie settings: " + e.Message);
                return (false, "Import failed: " + e.Message);
            }
        }

        private static readonly object _saveLock = new object();
        private static readonly JsonSerializerSettings _saveSerializerSettings = new JsonSerializerSettings
        {
            TypeNameAssemblyFormatHandling = TypeNameAssemblyFormatHandling.Simple,
            TypeNameHandling = TypeNameHandling.Objects
        };

        /// <summary>
        /// Serializes on the caller thread and writes to disk asynchronously so UI interactions never stall a frame.
        /// </summary>
        public static void Save(Settings settings)
        {
            try
            {
                string jsonString = JsonConvert.SerializeObject(settings, Formatting.Indented, _saveSerializerSettings);
                Task.Run(() => WriteSettingsFile(jsonString));
            }
            catch (Exception e)
            {
                Plugin.Logger.Error("Error serializing settings file: " + e.Message);
            }
        }

        public static void SaveSync(Settings settings)
        {
            try
            {
                string jsonString = JsonConvert.SerializeObject(settings, Formatting.Indented, _saveSerializerSettings);
                WriteSettingsFile(jsonString);
            }
            catch (Exception e)
            {
                Plugin.Logger.Error("Error saving settings file: " + e.Message);
            }
        }

        private static void WriteSettingsFile(string jsonString)
        {
            lock (_saveLock)
            {
                try
                {
                    string? dir = Path.GetDirectoryName(JsonPath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    string tmpPath = JsonPath + ".tmp";
                    File.WriteAllText(tmpPath, jsonString);
                    File.Move(tmpPath, JsonPath, overwrite: true);
                }
                catch (Exception e)
                {
                    Plugin.Logger.Error("Error writing settings file: " + e.Message);
                }
            }
        }
        #endregion
    }

    public enum FontSourceMode
    {
        Expressway = 0,
        Dalamud = 1,
        SystemFont = 2,
        CustomFile = 3
    }

    public enum RingAnimationType
    {
        None = 0,
        Spiral = 1,
        Sequential = 2,
        Fade = 3,
        Pop = 4,
        Bloom = 5
    }

    public enum RingEasingType
    {
        CubicOut = 0,
        QuintOut = 1,
        ExpoOut = 2,
        BackOut = 3,
        ElasticOut = 4,
        Linear = 5
    }
}
