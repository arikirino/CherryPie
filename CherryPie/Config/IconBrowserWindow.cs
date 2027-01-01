using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using DelvUI.Helpers;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CherryPie.Helpers;
using CherryPie.Models.Elements;
using Action = Lumina.Excel.Sheets.Action;

namespace CherryPie.Config
{
    public struct IconSelection
    {
        public IconSource Type;
        public uint GameIconId;
        public int FontAwesomeIconId;
        public Vector4 IconColor;
        public string CustomIconPath;

        public void ApplyTo(RingElement element)
        {
            element.IconType = Type;
            if (Type == IconSource.Game)
            {
                element.IconID = GameIconId;
            }
            else if (Type == IconSource.Dalamud)
            {
                element.FontAwesomeIconId = FontAwesomeIconId;
                element.IconColor = IconColor;
            }
            else
            {
                element.CustomIconPath = CustomIconPath;
            }
        }
    }

    public class IconBrowserWindow : Window
    {
        private readonly record struct DalamudIconEntry(FontAwesomeIcon Icon, int Code, string Name, string SearchKey);

        private float _scale => ImGuiHelpers.GlobalScale;
        private readonly Vector2 _iconSize = new(50, 50);

        private int _searchTypeIndex = 0;
        private string _searchTerm = "";
        private readonly List<uint> _searchResults = new();

        private string _dalamudSearch = "";
        private List<DalamudIconEntry>? _allDalamudIcons;
        private readonly List<DalamudIconEntry> _filteredDalamudIcons = new();
        private string _lastDalamudSearch = "\0";

        private string _pluginSearch = "";
        private string _customSearch = "";
        private string _customStatus = "";

        private BrowsableIcons? _browsableIcons;

        private IconSelection _selection;
        private bool _syncTab = false;
        private IconSource _activeTab = IconSource.Game;

        public Action<IconSelection>? OnSelect = null;

        public IconBrowserWindow(string name) : base(name)
        {
            Flags = ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
            Size = new Vector2(540, 520);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(420, 380),
                MaximumSize = new Vector2(1100, 1000)
            };

            PositionCondition = ImGuiCond.Appearing;
        }

        public void SetSelectionFrom(RingElement element)
        {
            _selection = new IconSelection
            {
                Type = element.IconType,
                GameIconId = element.IconID,
                FontAwesomeIconId = element.FontAwesomeIconId,
                IconColor = element.IconColor.W <= 0f ? Vector4.One : element.IconColor,
                CustomIconPath = element.CustomIconPath ?? ""
            };
            _activeTab = element.IconType;
            _syncTab = true;
            _customStatus = "";
        }

        public override void PreDraw()
        {
            DrawHelper.PushAccentColors();
        }

        public override void PostDraw()
        {
            DrawHelper.PopAccentColors();
        }

        public override void OnOpen()
        {
            _browsableIcons ??= new BrowsableIcons();
            EnsureDalamudIconsLoaded();
            CustomIconsHelper.RefreshCustomIcons();
            CustomIconsHelper.RefreshPluginIcons();
        }

        public override void OnClose()
        {
            Settings.Save(Plugin.Settings);
        }

        public override void Draw()
        {
            if (!ImGui.BeginTabBar("##CherryPie_Icon_Browser_TabBar"))
            {
                return;
            }

            if (BeginCategoryTab("In-Game##IconCat_Game", IconSource.Game))
            {
                DrawInGameTab();
                ImGui.EndTabItem();
            }

            if (BeginCategoryTab("Dalamud##IconCat_Dalamud", IconSource.Dalamud))
            {
                DrawDalamudTab();
                ImGui.EndTabItem();
            }

            if (BeginCategoryTab("Plugins##IconCat_Plugins", IconSource.Plugin))
            {
                DrawPluginsTab();
                ImGui.EndTabItem();
            }

            if (BeginCategoryTab("Custom##IconCat_Custom", IconSource.Custom))
            {
                DrawCustomTab();
                ImGui.EndTabItem();
            }

            _syncTab = false;
            ImGui.EndTabBar();
        }

        private bool BeginCategoryTab(string label, IconSource source)
        {
            ImGuiTabItemFlags flags = (_syncTab && _activeTab == source) ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
            bool open = ImGui.BeginTabItem(label, flags);
            if (open) _activeTab = source;
            return open;
        }

        private int ComputeColumns()
        {
            float availW = ImGui.GetContentRegionAvail().X;
            float cellW = (_iconSize.X * _scale) + ImGui.GetStyle().ItemSpacing.X;
            return Math.Max(1, (int)(availW / cellW));
        }

        private void DrawSelectionHighlight(Vector2 cursorPos, Vector2 tileSize)
        {
            Vector2 offset = new(2 * _scale);
            ImGui.PushStyleColor(ImGuiCol.Button, 0xAAFFFFFFu);
            ImGui.SetCursorPos(cursorPos - offset);
            ImGui.Button("##sel", tileSize + offset * 2);
            ImGui.PopStyleColor();
            ImGui.SetCursorPos(cursorPos);
        }

        #region In-Game Tab
        private void DrawInGameTab()
        {
            if (!ImGui.BeginTabBar("##CherryPie_InGame_SubTabs")) return;

            if (ImGui.BeginTabItem("Browse##InGame_Browse"))
            {
                DrawBrowseTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Search##InGame_Search"))
            {
                DrawSearchTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        private void DrawSearchTab()
        {
            ImGui.PushItemWidth(160 * _scale);
            if (ImGui.Combo("Type##InGameSearchType", ref _searchTypeIndex, _searchTypes, _searchTypes.Length))
            {
                UpdateSearch();
            }
            ImGui.PopItemWidth();

            ImGui.SameLine(0, 10 * _scale);
            ImGui.PushItemWidth(-1);
            if (ImGui.InputTextWithHint("##InGameSearchTerm", "Search (3+ chars)...", ref _searchTerm, 64))
            {
                UpdateSearch();
            }
            ImGui.PopItemWidth();

            ImGui.BeginChild("##IconSearch");
            DrawIconGrid(_searchResults);
            ImGui.EndChild();
        }

        private void UpdateSearch()
        {
            _searchResults.Clear();
            if (_searchTerm.Length <= 2) return;

            SearchIcons(_searchResults);
        }

        private void SearchIcons(List<uint> result)
        {
            HashSet<uint> seen = new();
            string term = _searchTerm;

            switch (_searchTypeIndex)
            {
                case 0:
                    {
                        ExcelSheet<Action>? sheet = Plugin.DataManager.GetExcelSheet<Action>();
                        if (sheet == null) return;
                        foreach (Action row in sheet)
                        {
                            if (row.Icon > 0 && row.Name.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) && seen.Add(row.Icon))
                                result.Add(row.Icon);
                        }
                        break;
                    }

                case 1:
                    {
                        ExcelSheet<Item>? sheet = Plugin.DataManager.GetExcelSheet<Item>();
                        if (sheet == null) return;
                        foreach (Item row in sheet)
                        {
                            if (row.Icon > 0 && row.Name.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) && seen.Add(row.Icon))
                                result.Add(row.Icon);
                        }
                        break;
                    }

                case 2:
                    {
                        ExcelSheet<EventItem>? sheet = Plugin.DataManager.GetExcelSheet<EventItem>();
                        if (sheet == null) return;
                        foreach (EventItem row in sheet)
                        {
                            if (row.Icon > 0 && row.Name.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) && seen.Add(row.Icon))
                                result.Add(row.Icon);
                        }
                        break;
                    }

                case 3:
                    {
                        ExcelSheet<Mount>? sheet = Plugin.DataManager.GetExcelSheet<Mount>();
                        if (sheet == null) return;
                        foreach (Mount row in sheet)
                        {
                            if (row.Icon > 0 && row.Singular.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) && seen.Add(row.Icon))
                                result.Add(row.Icon);
                        }
                        break;
                    }

                case 4:
                    {
                        ExcelSheet<Companion>? sheet = Plugin.DataManager.GetExcelSheet<Companion>();
                        if (sheet == null) return;
                        foreach (Companion row in sheet)
                        {
                            if (row.Icon > 0 && row.Singular.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) && seen.Add(row.Icon))
                                result.Add(row.Icon);
                        }
                        break;
                    }
            }
        }

        private void DrawBrowseTab()
        {
            ImGui.BeginChild("##IconBrowser");
            if (_browsableIcons == null || !_browsableIcons.IsReady)
            {
                ImGui.TextUnformatted("Loading icons...");
            }
            else
            {
                DrawIconGrid(_browsableIcons.IDs);
            }
            ImGui.EndChild();
        }

        private unsafe void DrawIconGrid(IReadOnlyList<uint> icons)
        {
            int count = icons.Count;
            if (count == 0) return;

            int columns = ComputeColumns();
            Vector2 tileSize = _iconSize * _scale;

            ImGuiListClipperPtr clipper = new(ImGuiNative.ImGuiListClipper());
            clipper.Begin((count + columns - 1) / columns, tileSize.Y + ImGui.GetStyle().ItemSpacing.Y);

            while (clipper.Step())
            {
                for (int row = clipper.DisplayStart; row < clipper.DisplayEnd; row++)
                {
                    int start = row * columns;
                    int end = Math.Min(start + columns, count);
                    bool first = true;

                    for (int i = start; i < end; i++)
                    {
                        uint iconId = icons[i];

                        ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(iconId) ?? TexturesHelper.GetTextureFromIconId(61502);
                        if (texture != null)
                        {
                            if (!first) ImGui.SameLine();
                            first = false;

                            Vector2 cursorPos = ImGui.GetCursorPos();
                            bool isSelected = _selection.Type == IconSource.Game && _selection.GameIconId == iconId;
                            if (isSelected)
                            {
                                DrawSelectionHighlight(cursorPos, tileSize);
                            }

                            ImGui.Image(texture.GetWrapOrEmpty().Handle, tileSize);

                            if (ImGui.IsItemHovered())
                            {
                                ImGui.SetTooltip($"{iconId}");
                                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                                {
                                    _selection.Type = IconSource.Game;
                                    _selection.GameIconId = iconId;
                                    OnSelect?.Invoke(_selection);
                                }
                            }
                        }
                    }
                }
            }

            clipper.Destroy();
        }
        #endregion

        #region Dalamud (Font Awesome) Tab
        private static readonly Regex _splitCamelRegex = new(@"(?<=[a-z0-9])(?=[A-Z])", RegexOptions.Compiled);

        private void EnsureDalamudIconsLoaded()
        {
            if (_allDalamudIcons != null) return;

            List<DalamudIconEntry> list = new();
            HashSet<int> seenCodes = new();

            foreach (FontAwesomeIcon icon in Enum.GetValues<FontAwesomeIcon>())
            {
                int code = (int)icon;
                if (code <= 0 || !seenCodes.Add(code)) continue;

                string rawName = icon.ToString();
                string prettyName = _splitCamelRegex.Replace(rawName, " ");
                list.Add(new DalamudIconEntry(icon, code, prettyName, (rawName + " " + prettyName).ToLowerInvariant()));
            }

            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            _allDalamudIcons = list;
            _lastDalamudSearch = "\0";
        }

        private unsafe void DrawDalamudTab()
        {
            EnsureDalamudIconsLoaded();

            float availW = ImGui.GetContentRegionAvail().X;
            ImGui.PushItemWidth(MathF.Max(120 * _scale, availW - 115 * _scale));
            ImGui.InputTextWithHint("##DalamudIconSearch", "Search Font Awesome icons...", ref _dalamudSearch, 64);
            ImGui.PopItemWidth();

            ImGui.SameLine(0, 8 * _scale);
            Vector4 color = _selection.IconColor;
            if (ImGui.ColorEdit4("##DalamudIconColor", ref color, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaBar))
            {
                _selection.IconColor = color;
                if (_selection.Type == IconSource.Dalamud && _selection.FontAwesomeIconId > 0)
                {
                    OnSelect?.Invoke(_selection);
                }
            }
            DrawHelper.SetTooltip("Icon color");

            ImGui.SameLine(0, 4 * _scale);
            if (ImGui.Button("Reset##DalamudColorReset"))
            {
                _selection.IconColor = Vector4.One;
                if (_selection.Type == IconSource.Dalamud && _selection.FontAwesomeIconId > 0)
                {
                    OnSelect?.Invoke(_selection);
                }
            }
            DrawHelper.SetTooltip("Reset color to white");

            if (_dalamudSearch != _lastDalamudSearch && _allDalamudIcons != null)
            {
                _lastDalamudSearch = _dalamudSearch;
                _filteredDalamudIcons.Clear();
                string needle = _dalamudSearch.Trim().ToLowerInvariant();
                if (needle.Length == 0)
                {
                    _filteredDalamudIcons.AddRange(_allDalamudIcons);
                }
                else
                {
                    foreach (DalamudIconEntry entry in _allDalamudIcons)
                    {
                        if (entry.SearchKey.Contains(needle, StringComparison.Ordinal))
                        {
                            _filteredDalamudIcons.Add(entry);
                        }
                    }
                }
            }

            ImGui.BeginChild("##DalamudIconGrid");
            int count = _filteredDalamudIcons.Count;
            if (count == 0)
            {
                ImGui.TextDisabled("No matching icons.");
            }
            else
            {
                int columns = ComputeColumns();
                Vector2 tileSize = _iconSize * _scale;
                ImDrawListPtr dl = ImGui.GetWindowDrawList();
                uint tileBg = DrawHelper.ColorToU32(0.12f, 0.11f, 0.16f, 0.75f);
                uint tileHoverBg = DrawHelper.ColorToU32(0.22f, 0.20f, 0.30f, 0.90f);
                float rounding = 6f * _scale;

                ImGuiListClipperPtr clipper = new(ImGuiNative.ImGuiListClipper());
                clipper.Begin((count + columns - 1) / columns, tileSize.Y + ImGui.GetStyle().ItemSpacing.Y);

                while (clipper.Step())
                {
                    for (int row = clipper.DisplayStart; row < clipper.DisplayEnd; row++)
                    {
                        int start = row * columns;
                        int end = Math.Min(start + columns, count);
                        bool first = true;

                        for (int i = start; i < end; i++)
                        {
                            DalamudIconEntry entry = _filteredDalamudIcons[i];
                            if (!first) ImGui.SameLine();
                            first = false;

                            Vector2 cursorPos = ImGui.GetCursorPos();
                            bool isSelected = _selection.Type == IconSource.Dalamud && _selection.FontAwesomeIconId == entry.Code;
                            if (isSelected)
                            {
                                DrawSelectionHighlight(cursorPos, tileSize);
                            }

                            Vector2 screenPos = ImGui.GetCursorScreenPos();
                            ImGui.InvisibleButton($"##fa_{entry.Code}", tileSize);
                            bool hovered = ImGui.IsItemHovered();

                            dl.AddRectFilled(screenPos, screenPos + tileSize, hovered ? tileHoverBg : tileBg, rounding);
                            DrawHelper.DrawFontAwesomeIcon(entry.Icon, screenPos, tileSize, _selection.IconColor, 1f, dl);

                            if (hovered)
                            {
                                ImGui.SetTooltip(entry.Name);
                                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                                {
                                    _selection.Type = IconSource.Dalamud;
                                    _selection.FontAwesomeIconId = entry.Code;
                                    OnSelect?.Invoke(_selection);
                                }
                            }
                        }
                    }
                }

                clipper.Destroy();
            }
            ImGui.EndChild();
        }
        #endregion

        #region Plugins Tab
        private unsafe void DrawPluginsTab()
        {
            float availW = ImGui.GetContentRegionAvail().X;
            ImGui.PushItemWidth(MathF.Max(120 * _scale, availW - 36 * _scale));
            ImGui.InputTextWithHint("##PluginIconSearch", "Search installed plugins...", ref _pluginSearch, 64);
            ImGui.PopItemWidth();

            ImGui.SameLine(0, 6 * _scale);
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button(FontAwesomeIcon.Sync.ToIconString() + "##RefreshPlugins"))
            {
                CustomIconsHelper.RefreshPluginIcons();
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Refresh plugin icons");

            IReadOnlyList<PluginIconEntry> allPlugins = CustomIconsHelper.GetPluginIcons();
            string filter = _pluginSearch.Trim();

            List<PluginIconEntry> visible = new(allPlugins.Count);
            bool anyFetching = false;
            for (int i = 0; i < allPlugins.Count; i++)
            {
                PluginIconEntry p = allPlugins[i];
                if (p.IsFetching) anyFetching = true;
                if (p.FetchFailed && string.IsNullOrEmpty(p.LocalPath)) continue;

                if (filter.Length > 0 &&
                    !p.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                    !p.InternalName.Contains(filter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                visible.Add(p);
            }

            if (anyFetching)
            {
                ImGui.TextDisabled("Loading plugin icons...");
            }

            ImGui.BeginChild("##PluginIconGrid");
            if (visible.Count == 0)
            {
                ImGui.TextDisabled(allPlugins.Count == 0 ? "No installed plugin icons found." : "No matching plugins.");
            }
            else
            {
                int columns = ComputeColumns();
                Vector2 tileSize = _iconSize * _scale;
                ImDrawListPtr dl = ImGui.GetWindowDrawList();
                uint placeholderBg = DrawHelper.ColorToU32(0.14f, 0.13f, 0.18f, 0.8f);

                ImGuiListClipperPtr clipper = new(ImGuiNative.ImGuiListClipper());
                clipper.Begin((visible.Count + columns - 1) / columns, tileSize.Y + ImGui.GetStyle().ItemSpacing.Y);

                while (clipper.Step())
                {
                    for (int row = clipper.DisplayStart; row < clipper.DisplayEnd; row++)
                    {
                        int start = row * columns;
                        int end = Math.Min(start + columns, visible.Count);
                        bool first = true;

                        for (int i = start; i < end; i++)
                        {
                            PluginIconEntry entry = visible[i];
                            if (!first) ImGui.SameLine();
                            first = false;

                            Vector2 cursorPos = ImGui.GetCursorPos();
                            bool isSelected = _selection.Type == IconSource.Plugin &&
                                string.Equals(_selection.CustomIconPath, entry.InternalName, StringComparison.OrdinalIgnoreCase);

                            if (isSelected)
                            {
                                DrawSelectionHighlight(cursorPos, tileSize);
                            }

                            ISharedImmediateTexture? texture = !string.IsNullOrEmpty(entry.LocalPath)
                                ? TexturesHelper.GetTextureFromPath(entry.LocalPath)
                                : null;

                            if (texture != null)
                            {
                                ImGui.Image(texture.GetWrapOrEmpty().Handle, tileSize);
                            }
                            else
                            {
                                Vector2 screenPos = ImGui.GetCursorScreenPos();
                                ImGui.InvisibleButton($"##plg_{entry.InternalName}", tileSize);
                                dl.AddRectFilled(screenPos, screenPos + tileSize, placeholderBg, 6f * _scale);
                                Vector2 dotsSize = ImGui.CalcTextSize("...");
                                dl.AddText(screenPos + (tileSize - dotsSize) * 0.5f, 0xFFAAAAAAu, "...");
                            }

                            if (ImGui.IsItemHovered())
                            {
                                string tip = string.Equals(entry.DisplayName, entry.InternalName, StringComparison.OrdinalIgnoreCase)
                                    ? entry.DisplayName
                                    : $"{entry.DisplayName} ({entry.InternalName})";
                                ImGui.SetTooltip(tip);

                                if (texture != null && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                                {
                                    CustomIconsHelper.EnsurePluginIconCached(entry);
                                    _selection.Type = IconSource.Plugin;
                                    _selection.CustomIconPath = entry.InternalName;
                                    OnSelect?.Invoke(_selection);
                                }
                            }
                        }
                    }
                }

                clipper.Destroy();
            }
            ImGui.EndChild();
        }
        #endregion

        #region Custom Icons Tab
        private unsafe void DrawCustomTab()
        {
            if (ImGui.Button("Upload Icon...##UploadCustomIcon"))
            {
                Plugin.FileDialogManager.OpenFileDialog(
                    "Upload Custom Icon",
                    "Image files (*.png, *.jpg, *.jpeg, *.bmp, *.webp){.png,.jpg,.jpeg,.bmp,.webp}",
                    (bool ok, string path) =>
                    {
                        if (!ok || string.IsNullOrWhiteSpace(path)) return;

                        var (success, fileName, error) = CustomIconsHelper.UploadCustomIcon(path);
                        if (success)
                        {
                            _customStatus = "";
                            _selection.Type = IconSource.Custom;
                            _selection.CustomIconPath = fileName;
                            OnSelect?.Invoke(_selection);
                        }
                        else
                        {
                            _customStatus = error;
                        }
                    }
                );
            }
            DrawHelper.SetTooltip("Pick an image file to copy into Cherry Pie");

            ImGui.SameLine(0, 6 * _scale);
            if (ImGui.Button("Open Folder##OpenCustomFolder"))
            {
                CustomIconsHelper.OpenCustomIconsFolder();
            }
            DrawHelper.SetTooltip("Open the CustomIcons folder");

            ImGui.SameLine(0, 6 * _scale);
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button(FontAwesomeIcon.Sync.ToIconString() + "##RefreshCustom"))
            {
                CustomIconsHelper.RefreshCustomIcons();
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Refresh custom icons");

            if (!string.IsNullOrEmpty(_customStatus))
            {
                ImGui.TextColored(new Vector4(0.95f, 0.45f, 0.45f, 1f), _customStatus);
            }

            IReadOnlyList<CustomIconEntry> allCustom = CustomIconsHelper.GetCustomIcons();
            if (allCustom.Count > 0)
            {
                ImGui.PushItemWidth(-1);
                ImGui.InputTextWithHint("##CustomIconSearch", "Filter custom icons...", ref _customSearch, 64);
                ImGui.PopItemWidth();
            }

            string filter = _customSearch.Trim();
            List<CustomIconEntry> visible = new(allCustom.Count);
            for (int i = 0; i < allCustom.Count; i++)
            {
                if (filter.Length == 0 || allCustom[i].FileName.Contains(filter, StringComparison.OrdinalIgnoreCase))
                {
                    visible.Add(allCustom[i]);
                }
            }

            string? toDelete = null;

            ImGui.BeginChild("##CustomIconGrid");
            if (allCustom.Count == 0)
            {
                ImGui.TextWrapped("No custom icons yet. Click Upload Icon to add a PNG, JPG, BMP, or WEBP.");
            }
            else if (visible.Count == 0)
            {
                ImGui.TextDisabled("No matching custom icons.");
            }
            else
            {
                int columns = ComputeColumns();
                Vector2 tileSize = _iconSize * _scale;

                ImGuiListClipperPtr clipper = new(ImGuiNative.ImGuiListClipper());
                clipper.Begin((visible.Count + columns - 1) / columns, tileSize.Y + ImGui.GetStyle().ItemSpacing.Y);

                while (clipper.Step())
                {
                    for (int row = clipper.DisplayStart; row < clipper.DisplayEnd; row++)
                    {
                        int start = row * columns;
                        int end = Math.Min(start + columns, visible.Count);
                        bool first = true;

                        for (int i = start; i < end; i++)
                        {
                            CustomIconEntry entry = visible[i];
                            ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromPath(entry.FullPath);
                            if (texture == null) continue;

                            if (!first) ImGui.SameLine();
                            first = false;

                            ImGui.PushID(entry.FileName);
                            Vector2 cursorPos = ImGui.GetCursorPos();
                            bool isSelected = _selection.Type == IconSource.Custom &&
                                string.Equals(_selection.CustomIconPath, entry.FileName, StringComparison.OrdinalIgnoreCase);

                            if (isSelected)
                            {
                                DrawSelectionHighlight(cursorPos, tileSize);
                            }

                            ImGui.Image(texture.GetWrapOrEmpty().Handle, tileSize);

                            if (ImGui.IsItemHovered())
                            {
                                ImGui.SetTooltip(Path.GetFileNameWithoutExtension(entry.FileName) + "\nRight-click to delete");
                                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                                {
                                    _selection.Type = IconSource.Custom;
                                    _selection.CustomIconPath = entry.FileName;
                                    OnSelect?.Invoke(_selection);
                                }
                            }

                            if (ImGui.BeginPopupContextItem("##CustomCtx"))
                            {
                                if (ImGui.MenuItem("Delete"))
                                {
                                    toDelete = entry.FileName;
                                }
                                ImGui.EndPopup();
                            }

                            ImGui.PopID();
                        }
                    }
                }

                clipper.Destroy();
            }
            ImGui.EndChild();

            if (toDelete != null)
            {
                CustomIconsHelper.DeleteCustomIcon(toDelete);
            }
        }
        #endregion

        private static readonly string[] _searchTypes =
        {
            "Action",
            "Item",
            "Key Item",
            "Mount",
            "Companion"
        };
    }

    internal class BrowsableIcons
    {
        private static readonly Range[] _ranges = {
            new Range(66000, 66399), // macro
            new Range(62000, 62599), // job
            new Range(62801, 62899), // gear set
            new Range(1, 125), // system
            new Range(901, 906), // chocobo
            new Range(516, 532), // carbuncle
            new Range(61200, 61250), // marks
            new Range(61290, 61390), // marks
            new Range(64001, 64186), // emotes 1
            new Range(64326, 64413), // emotes 2
            new Range(65001, 65900), // currency
            new Range(91000, 94999), // symbols
        };

        private static readonly HashSet<uint> _excluded = new()
        {
            66000, 66020, 66040, 66060, 66080, 66100, 66120, 66140, 66160, 66180, 66300,
            62000, 62100, 62200, 62250, 62275, 62300, 62400, 62500, 62520, 62580, 61200,
            61210, 61220, 61230, 61240, 61250, 61290, 61300, 61310, 61320, 61330, 61340,
            61350, 61370, 61377, 61390, 100, 64100, 64150, 64160,
        };

        public List<uint> IDs { get; private set; } = new();
        public volatile bool IsReady;

        public BrowsableIcons()
        {
            Task.Run(() =>
            {
                List<uint> ids = new(2048);
                foreach (Range range in _ranges)
                {
                    for (int i = range.Start.Value; i <= range.End.Value; i++)
                    {
                        uint id = (uint)i;
                        if (_excluded.Contains(id) || !IsIDValid(i)) continue;

                        ids.Add(id);
                    }
                }

                IDs = ids;
                IsReady = true;
            });
        }

        private static bool IsIDValid(int id)
        {
            try
            {
                string path = $"ui/icon/{id / 1000 * 1000:000000}/{id:000000}_hr1.tex";
                return Plugin.DataManager.FileExists(path);
            }
            catch
            {
                return false;
            }
        }
    }
}
