using Dalamud;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Bindings.ImGui;
using System;
using System.Collections.Generic;
using System.IO;
using CherryPie.Config;

namespace CherryPie.Helpers
{
    internal static class FontsHelper
    {
        public static bool DefaultFontBuilt { get; private set; }
        public static IFontHandle? DefaultFont { get; private set; } = null!;
        public static IFontHandle? LargeIconFont { get; private set; } = null!;

        public static ILockedImFont? LockIconFont()
        {
            if (LargeIconFont != null && LargeIconFont.Available)
            {
                return LargeIconFont.Lock();
            }

            return null;
        }

        public static void LoadIconFont()
        {
            LargeIconFont?.Dispose();
            LargeIconFont = null;

            try
            {
                LargeIconFont = Plugin.UiBuilder.FontAtlas.NewDelegateFontHandle(
                    e => e.OnPreBuild(tk => tk.AddDalamudAssetFont(DalamudAsset.FontAwesomeFreeSolid, new SafeFontConfig { SizePx = 48 }))
                );
            }
            catch (Exception e)
            {
                Plugin.Logger.Warning("Failed to load high-res icon font, falling back to default: " + e.Message);
            }
        }

        private static bool _fontPushed = false;
        private static List<(string Label, string FileName)>? _systemFonts;

        public static IReadOnlyList<(string Label, string FileName)> GetSystemFonts()
        {
            if (_systemFonts != null) return _systemFonts;

            List<(string Label, string FileName)> fonts = new List<(string, string)>();
            try
            {
                string fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                if (Directory.Exists(fontsDir))
                {
                    foreach (string file in Directory.EnumerateFiles(fontsDir))
                    {
                        string ext = Path.GetExtension(file);
                        if (!ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".otf", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string fileName = Path.GetFileName(file);
                        string label = Path.GetFileNameWithoutExtension(file);
                        fonts.Add((label, fileName));
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.Warning("Failed to enumerate Windows fonts: " + e.Message);
            }

            fonts.Sort((a, b) => string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase));
            _systemFonts = fonts;
            return _systemFonts;
        }

        public static void ClearFont()
        {
            DefaultFont?.Dispose();
            DefaultFont = null;
            DefaultFontBuilt = false;
        }

        public static void ClearAllFonts()
        {
            ClearFont();
            LargeIconFont?.Dispose();
            LargeIconFont = null;
        }

        public static unsafe void LoadFont()
        {
            ClearFont();

            Settings s = Plugin.Settings;
            int fontSize = Math.Clamp(s.FontSize, 10, 48);

            if (!s.UseCustomFont || s.FontSource == FontSourceMode.Dalamud)
            {
                try
                {
                    DefaultFont = Plugin.UiBuilder.FontAtlas.NewDelegateFontHandle(
                        e => e.OnPreBuild(tk => tk.AddDalamudDefaultFont(fontSize))
                    );
                    DefaultFontBuilt = true;
                }
                catch (Exception e)
                {
                    Plugin.Logger.Error("Dalamud default font failed to load: " + e.Message);
                }
                return;
            }

            string? path = ResolveFontPath(s);
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                Plugin.Logger.Warning($"Font file not found ({path ?? "null"}), falling back to Dalamud default font.");
                return;
            }

            try
            {
                DefaultFont = Plugin.UiBuilder.FontAtlas.NewDelegateFontHandle(
                    e => e.OnPreBuild(
                        tk => tk.AddFontFromFile(
                            path,
                            new SafeFontConfig
                            {
                                SizePx = fontSize
                            }
                        )
                    )
                );

                DefaultFontBuilt = true;
            }
            catch (Exception e)
            {
                Plugin.Logger.Error("Font failed to load: " + e.Message);
            }
        }

        private static string? ResolveFontPath(Settings s)
        {
            switch (s.FontSource)
            {
                case FontSourceMode.Expressway:
                    return Path.Combine(Path.GetDirectoryName(Plugin.AssemblyLocation) ?? "", "Media", "Expressway.ttf");

                case FontSourceMode.SystemFont:
                    if (string.IsNullOrWhiteSpace(s.SystemFontFile)) return null;
                    string fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                    return Path.Combine(fontsDir, s.SystemFontFile);

                case FontSourceMode.CustomFile:
                    return s.CustomFontPath?.Trim().Trim('"');

                default:
                    return null;
            }
        }

        public static void PushFont(float scale)
        {
            _fontPushed = false;
            ImGui.SetWindowFontScale(scale);

            if (!DefaultFontBuilt)
            {
                return;
            }

            DefaultFont?.Push();
            _fontPushed = true;
        }

        public static void PopFont()
        {
            ImGui.SetWindowFontScale(1);

            if (_fontPushed)
            {
                DefaultFont?.Pop();
                _fontPushed = false;
            }
        }
    }
}
