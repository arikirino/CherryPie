using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin;
using DelvUI.Helpers;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace CherryPie.Helpers
{
    public readonly record struct CustomIconEntry(string FileName, string FullPath);

    public class PluginIconEntry
    {
        public string InternalName { get; init; } = "";
        public string DisplayName { get; init; } = "";
        public string? LocalPath { get; set; }
        public string? IconUrl { get; set; }
        public bool IsFetching { get; set; }
        public bool FetchFailed { get; set; }
    }

    internal static class CustomIconsHelper
    {
        private static readonly HashSet<string> _supportedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".webp"
        };

        private static readonly HttpClient _http = new()
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        private static readonly ConcurrentDictionary<string, string?> _pluginPathCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, bool> _inFlightDownloads = new(StringComparer.OrdinalIgnoreCase);

        private static List<CustomIconEntry> _customIcons = new();
        private static List<PluginIconEntry> _pluginIcons = new();
        private static bool _customIconsLoaded = false;
        private static bool _pluginIconsLoaded = false;

        public static string CustomIconsDirectory
        {
            get
            {
                string dir = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "CustomIcons");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string PluginIconsCacheDirectory
        {
            get
            {
                string dir = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "PluginIcons");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static IReadOnlyList<CustomIconEntry> GetCustomIcons()
        {
            if (!_customIconsLoaded)
            {
                RefreshCustomIcons();
            }
            return _customIcons;
        }

        public static void RefreshCustomIcons()
        {
            List<CustomIconEntry> list = new();
            try
            {
                string dir = CustomIconsDirectory;
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    string ext = Path.GetExtension(file);
                    if (!_supportedExtensions.Contains(ext)) continue;

                    list.Add(new CustomIconEntry(Path.GetFileName(file), file));
                }

                list.Sort((a, b) => string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception e)
            {
                Plugin.Logger.Warning("Failed to enumerate custom icons: " + e.Message);
            }

            _customIcons = list;
            _customIconsLoaded = true;
        }

        public static (bool Success, string FileName, string Error) UploadCustomIcon(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            {
                return (false, "", "File not found.");
            }

            string ext = Path.GetExtension(sourcePath);
            if (!_supportedExtensions.Contains(ext))
            {
                return (false, "", "Unsupported image format. Use PNG, JPG, BMP, or WEBP.");
            }

            try
            {
                string dir = CustomIconsDirectory;
                string baseName = Path.GetFileNameWithoutExtension(sourcePath);
                string safeBase = SanitizeFileName(baseName);
                if (string.IsNullOrWhiteSpace(safeBase)) safeBase = "icon";

                string destName = safeBase + ext.ToLowerInvariant();
                string destPath = Path.Combine(dir, destName);

                // If the source is already inside CustomIcons, just return its filename
                if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
                {
                    RefreshCustomIcons();
                    return (true, destName, "");
                }

                int suffix = 1;
                while (File.Exists(destPath))
                {
                    destName = $"{safeBase}_{suffix}{ext.ToLowerInvariant()}";
                    destPath = Path.Combine(dir, destName);
                    suffix++;
                }

                File.Copy(sourcePath, destPath, overwrite: false);
                RefreshCustomIcons();
                return (true, destName, "");
            }
            catch (Exception e)
            {
                Plugin.Logger.Error("Failed to upload custom icon: " + e.Message);
                return (false, "", "Couldn't copy image: " + e.Message);
            }
        }

        public static bool DeleteCustomIcon(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return false;

            try
            {
                string fullPath = ResolveCustomIconPath(fileName);
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
                RefreshCustomIcons();
                return true;
            }
            catch (Exception e)
            {
                Plugin.Logger.Warning("Failed to delete custom icon: " + e.Message);
                return false;
            }
        }

        public static string ResolveCustomIconPath(string storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath)) return "";
            if (Path.IsPathRooted(storedPath)) return storedPath;
            return Path.Combine(CustomIconsDirectory, storedPath);
        }

        public static ISharedImmediateTexture? GetCustomIconTexture(string storedPath)
        {
            string fullPath = ResolveCustomIconPath(storedPath);
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath)) return null;
            return TexturesHelper.GetTextureFromPath(fullPath);
        }

        public static IDalamudTextureWrap? GetCustomIconWrap(string storedPath)
        {
            string fullPath = ResolveCustomIconPath(storedPath);
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath)) return null;
            return TexturesHelper.GetDownsampledIconWrap(fullPath);
        }

        public static void OpenCustomIconsFolder()
        {
            try
            {
                string dir = CustomIconsDirectory;
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
            catch (Exception e)
            {
                Plugin.Logger.Warning("Failed to open custom icons folder: " + e.Message);
            }
        }

        public static IReadOnlyList<PluginIconEntry> GetPluginIcons()
        {
            if (!_pluginIconsLoaded)
            {
                RefreshPluginIcons();
            }
            return _pluginIcons;
        }

        public static void RefreshPluginIcons()
        {
            List<PluginIconEntry> entries = new();
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

            string? xivLauncherRoot = GetXivLauncherRoot();
            string installedPluginsDir = xivLauncherRoot != null ? Path.Combine(xivLauncherRoot, "installedPlugins") : "";

            try
            {
                foreach (IExposedPlugin plugin in Plugin.PluginInterface.InstalledPlugins)
                {
                    string internalName = plugin.InternalName;
                    if (string.IsNullOrWhiteSpace(internalName) || !seen.Add(internalName)) continue;

                    string displayName = string.IsNullOrWhiteSpace(plugin.Name) ? internalName : plugin.Name;
                    string? localPath = FindLocalPluginIcon(internalName, plugin.Version?.ToString(), installedPluginsDir);
                    string? iconUrl = TryGetManifestIconUrl(plugin, internalName, plugin.Version?.ToString(), installedPluginsDir);

                    PluginIconEntry entry = new()
                    {
                        InternalName = internalName,
                        DisplayName = displayName,
                        LocalPath = localPath,
                        IconUrl = iconUrl
                    };

                    if (localPath != null)
                    {
                        _pluginPathCache[internalName] = localPath;
                    }
                    else if (!string.IsNullOrWhiteSpace(iconUrl))
                    {
                        QueuePluginIconDownload(entry);
                    }

                    // Only show plugins that have a local icon or an icon URL to fetch
                    if (localPath != null || !string.IsNullOrWhiteSpace(iconUrl))
                    {
                        entries.Add(entry);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.Warning("Failed to enumerate installed plugins: " + e.Message);
            }

            entries.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            _pluginIcons = entries;
            _pluginIconsLoaded = true;
        }

        public static ISharedImmediateTexture? GetPluginIconTexture(string internalName)
        {
            if (string.IsNullOrWhiteSpace(internalName)) return null;

            if (_pluginPathCache.TryGetValue(internalName, out string? cached) && !string.IsNullOrEmpty(cached) && File.Exists(cached))
            {
                return TexturesHelper.GetTextureFromPath(cached);
            }

            string? xivLauncherRoot = GetXivLauncherRoot();
            string installedPluginsDir = xivLauncherRoot != null ? Path.Combine(xivLauncherRoot, "installedPlugins") : "";
            string? found = FindLocalPluginIcon(internalName, null, installedPluginsDir);
            if (!string.IsNullOrEmpty(found) && File.Exists(found))
            {
                _pluginPathCache[internalName] = found;
                return TexturesHelper.GetTextureFromPath(found);
            }

            return null;
        }

        public static IDalamudTextureWrap? GetPluginIconWrap(string internalName)
        {
            if (string.IsNullOrWhiteSpace(internalName)) return null;

            if (_pluginPathCache.TryGetValue(internalName, out string? cached) && !string.IsNullOrEmpty(cached) && File.Exists(cached))
            {
                return TexturesHelper.GetDownsampledIconWrap(cached);
            }

            string? xivLauncherRoot = GetXivLauncherRoot();
            string installedPluginsDir = xivLauncherRoot != null ? Path.Combine(xivLauncherRoot, "installedPlugins") : "";
            string? found = FindLocalPluginIcon(internalName, null, installedPluginsDir);
            if (!string.IsNullOrEmpty(found) && File.Exists(found))
            {
                _pluginPathCache[internalName] = found;
                return TexturesHelper.GetDownsampledIconWrap(found);
            }

            return null;
        }

        public static string? EnsurePluginIconCached(PluginIconEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.LocalPath) && File.Exists(entry.LocalPath))
            {
                // Copy into our PluginIcons cache so it persists even if the plugin updates its versioned folder
                try
                {
                    string ext = Path.GetExtension(entry.LocalPath);
                    if (string.IsNullOrEmpty(ext)) ext = ".png";
                    string cachePath = Path.Combine(PluginIconsCacheDirectory, SanitizeFileName(entry.InternalName) + ext.ToLowerInvariant());
                    if (!string.Equals(Path.GetFullPath(entry.LocalPath), Path.GetFullPath(cachePath), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(entry.LocalPath, cachePath, overwrite: true);
                    }
                    _pluginPathCache[entry.InternalName] = cachePath;
                    return cachePath;
                }
                catch
                {
                    return entry.LocalPath;
                }
            }

            return null;
        }

        private static void QueuePluginIconDownload(PluginIconEntry entry)
        {
            if (string.IsNullOrWhiteSpace(entry.IconUrl)) return;
            if (!_inFlightDownloads.TryAdd(entry.InternalName, true)) return;

            entry.IsFetching = true;
            string url = entry.IconUrl;
            string internalName = entry.InternalName;

            Task.Run(async () =>
            {
                try
                {
                    byte[] bytes = await _http.GetByteArrayAsync(url).ConfigureAwait(false);
                    if (bytes.Length == 0)
                    {
                        entry.FetchFailed = true;
                        return;
                    }

                    string ext = ".png";
                    if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
                    {
                        string urlExt = Path.GetExtension(uri.AbsolutePath);
                        if (_supportedExtensions.Contains(urlExt))
                        {
                            ext = urlExt.ToLowerInvariant();
                        }
                    }

                    string cachePath = Path.Combine(PluginIconsCacheDirectory, SanitizeFileName(internalName) + ext);
                    string tmpPath = cachePath + ".tmp";
                    await File.WriteAllBytesAsync(tmpPath, bytes).ConfigureAwait(false);
                    File.Move(tmpPath, cachePath, overwrite: true);

                    entry.LocalPath = cachePath;
                    _pluginPathCache[internalName] = cachePath;
                }
                catch (Exception e)
                {
                    entry.FetchFailed = true;
                    Plugin.Logger.Debug($"Failed to download icon for {internalName}: {e.Message}");
                }
                finally
                {
                    entry.IsFetching = false;
                    _inFlightDownloads.TryRemove(internalName, out _);
                }
            });
        }

        private static string? GetXivLauncherRoot()
        {
            try
            {
                string configDir = Plugin.PluginInterface.GetPluginConfigDirectory();
                // configDir = ...\XIVLauncher\pluginConfigs\CherryPie
                DirectoryInfo? pluginConfigs = Directory.GetParent(configDir);
                return pluginConfigs?.Parent?.FullName;
            }
            catch
            {
                return null;
            }
        }

        private static string? FindLocalPluginIcon(string internalName, string? version, string installedPluginsDir)
        {
            // 1. Check CherryPie's own PluginIcons cache first
            string safeName = SanitizeFileName(internalName);
            string cacheDir = PluginIconsCacheDirectory;
            foreach (string ext in _supportedExtensions)
            {
                string cached = Path.Combine(cacheDir, safeName + ext);
                if (File.Exists(cached)) return cached;
            }

            // 2. Special case: CherryPie itself
            if (string.Equals(internalName, "CherryPie", StringComparison.OrdinalIgnoreCase))
            {
                string? ownDir = Path.GetDirectoryName(Plugin.AssemblyLocation);
                string? ownIcon = ProbePluginFolderForIcon(ownDir, internalName);
                if (ownIcon != null) return ownIcon;
            }

            // 3. Check installedPlugins\<InternalName>\<Version>\ (or latest version subdir)
            if (!string.IsNullOrEmpty(installedPluginsDir))
            {
                string pluginRoot = Path.Combine(installedPluginsDir, internalName);
                if (Directory.Exists(pluginRoot))
                {
                    if (!string.IsNullOrWhiteSpace(version))
                    {
                        string? icon = ProbePluginFolderForIcon(Path.Combine(pluginRoot, version), internalName);
                        if (icon != null) return icon;
                    }

                    string? directIcon = ProbePluginFolderForIcon(pluginRoot, internalName);
                    if (directIcon != null) return directIcon;

                    try
                    {
                        foreach (string subDir in Directory.EnumerateDirectories(pluginRoot))
                        {
                            string? icon = ProbePluginFolderForIcon(subDir, internalName);
                            if (icon != null) return icon;
                        }
                    }
                    catch { }
                }
            }

            return null;
        }

        private static string? ProbePluginFolderForIcon(string? folder, string internalName)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;

            string[] candidates =
            {
                Path.Combine(folder, "images", "icon.png"),
                Path.Combine(folder, "Media", "icon.png"),
                Path.Combine(folder, "icon.png"),
                Path.Combine(folder, internalName + ".png"),
                Path.Combine(folder, "images", "icon.jpg"),
                Path.Combine(folder, "icon.jpg"),
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }

            return null;
        }

        private static string? TryGetManifestIconUrl(IExposedPlugin plugin, string internalName, string? version, string installedPluginsDir)
        {
            try
            {
                string? url = plugin.Manifest?.IconUrl;
                if (!string.IsNullOrWhiteSpace(url)) return url;
            }
            catch { }

            // Fallback: read local <InternalName>.json manifest in installedPlugins
            if (string.IsNullOrEmpty(installedPluginsDir)) return null;

            string pluginRoot = Path.Combine(installedPluginsDir, internalName);
            if (!Directory.Exists(pluginRoot)) return null;

            List<string> manifestCandidates = new();
            if (!string.IsNullOrWhiteSpace(version))
            {
                manifestCandidates.Add(Path.Combine(pluginRoot, version, internalName + ".json"));
            }
            manifestCandidates.Add(Path.Combine(pluginRoot, internalName + ".json"));

            try
            {
                foreach (string subDir in Directory.EnumerateDirectories(pluginRoot))
                {
                    manifestCandidates.Add(Path.Combine(subDir, internalName + ".json"));
                }
            }
            catch { }

            for (int i = 0; i < manifestCandidates.Count; i++)
            {
                string path = manifestCandidates[i];
                if (!File.Exists(path)) continue;

                try
                {
                    JObject jo = JObject.Parse(File.ReadAllText(path));
                    string? iconUrl = jo.Value<string>("IconUrl");
                    if (!string.IsNullOrWhiteSpace(iconUrl)) return iconUrl;
                }
                catch { }
            }

            return null;
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0)
                {
                    chars[i] = '_';
                }
            }
            return new string(chars).Trim();
        }
    }
}
