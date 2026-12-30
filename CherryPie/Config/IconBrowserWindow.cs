using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using DelvUI.Helpers;
using Dalamud.Bindings.ImGui;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Action = Lumina.Excel.Sheets.Action;

namespace CherryPie.Config
{
    public class IconBrowserWindow : Window
    {
        private float _scale => ImGuiHelpers.GlobalScale;
        private int _columns;
        private Vector2 IconSize = new Vector2(50);

        private int _searchTypeIndex = 0;
        private string _searchTerm = "";
        private List<uint> _searchResults = new List<uint>();

        private BrowsableIcons? _browsableIcons;

        public uint? _selectedId = null;
        public Action<uint>? OnSelect = null;

        public IconBrowserWindow(string name) : base(name)
        {
            Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollWithMouse;
            Size = new Vector2(500, 500);

            _columns = (int)(500 / (IconSize.X + ImGui.GetStyle().ItemSpacing.X));

            PositionCondition = ImGuiCond.Appearing;
        }

        public override void OnOpen()
        {
            _browsableIcons ??= new BrowsableIcons();
        }

        public override void OnClose()
        {
        }

        public override void Draw()
        {
            if (!ImGui.BeginTabBar("##CherryPie_Icon_Browser_TabBar"))
            {
                return;
            }

            if (ImGui.BeginTabItem("Browse ##CherryPie_Icon_Browse_Tab"))
            {
                DrawBrowseTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Search ##CherryPie_Icon_Search_Tab"))
            {
                DrawSearchTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        private void DrawSearchTab()
        {
            if (ImGui.Combo("Type", ref _searchTypeIndex, _searchTypes, _searchTypes.Length))
            {
                UpdateSearch();
            }

            if (ImGui.InputText("Search", ref _searchTerm, 64))
            {
                UpdateSearch();
            }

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
            HashSet<uint> seen = new HashSet<uint>();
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
                            {
                                result.Add(row.Icon);
                            }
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
                            {
                                result.Add(row.Icon);
                            }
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
                            {
                                result.Add(row.Icon);
                            }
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
                            {
                                result.Add(row.Icon);
                            }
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
                            {
                                result.Add(row.Icon);
                            }
                        }
                        break;
                    }
            }
        }

        private unsafe void DrawBrowseTab()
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

            ImGuiListClipperPtr clipper = new ImGuiListClipperPtr(ImGuiNative.ImGuiListClipper());
            clipper.Begin((count + _columns - 1) / _columns, (IconSize.Y * _scale) + ImGui.GetStyle().ItemSpacing.Y);

            while (clipper.Step())
            {
                for (int row = clipper.DisplayStart; row < clipper.DisplayEnd; row++)
                {
                    int start = row * _columns;
                    int end = Math.Min(start + _columns, count);

                    bool first = true;

                    for (int i = start; i < end; i++)
                    {
                        uint iconId = icons[i];

                        ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(iconId) ?? TexturesHelper.GetTextureFromIconId(61502);
                        if (texture != null)
                        {
                            if (!first)
                            {
                                ImGui.SameLine();
                            }
                            first = false;

                            Vector2 cursorPos = ImGui.GetCursorPos();

                            // selected
                            if (_selectedId.HasValue && _selectedId.Value == iconId)
                            {
                                Vector2 offset = new Vector2(2);
                                ImGui.PushStyleColor(ImGuiCol.Button, 0xAAFFFFFF);
                                ImGui.SetCursorPos(cursorPos - offset);
                                ImGui.Button("", IconSize * _scale + offset * 2);
                                ImGui.PopStyleColor();
                            }

                            ImGui.SetCursorPos(cursorPos);
                            ImGui.Image(texture.GetWrapOrEmpty().Handle, IconSize * _scale);
                        }

                        if (ImGui.IsItemHovered())
                        {
                            ImGui.SetTooltip($"{iconId}");

                            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                            {
                                _selectedId = iconId;
                                OnSelect?.Invoke(iconId);
                            }
                        }
                    }
                }
            }

            clipper.Destroy();
        }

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

        private static readonly HashSet<uint> _excluded = new HashSet<uint>()
        {
            66000, 66020, 66040, 66060, 66080, 66100, 66120, 66140, 66160, 66180, 66300,
            62000, 62100, 62200, 62250, 62275, 62300, 62400, 62500, 62520, 62580, 61200,
            61210, 61220, 61230, 61240, 61250, 61290, 61300, 61310, 61320, 61330, 61340,
            61350, 61370, 61377, 61390, 100, 64100, 64150, 64160,
        };

        public List<uint> IDs { get; private set; } = new List<uint>();
        public volatile bool IsReady;

        public BrowsableIcons()
        {
            Task.Run(() =>
            {
                List<uint> ids = new List<uint>(2048);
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
