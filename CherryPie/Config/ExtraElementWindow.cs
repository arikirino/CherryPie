using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using DelvUI.Helpers;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using CherryPie.Models.Elements;

namespace CherryPie.Config
{
    public class ExtraElementWindow : RingElementWindow
    {
        private readonly record struct ExtraEntry(uint Id, string Name, uint IconId);

        private ExtraElement? _extraElement;
        public ExtraElement? ExtraElement
        {
            get => _extraElement;
            set
            {
                _extraElement = value;
                _inputText = "";
                if (value != null)
                {
                    _activeTab = value.Kind;
                    _syncTab = true;
                }
            }
        }

        protected override RingElement? Element
        {
            get => ExtraElement;
            set => ExtraElement = value is ExtraElement e ? e : null;
        }

        private ExtraActionKind _activeTab = ExtraActionKind.Mount;
        private bool _syncTab = false;
        private bool _ownedOnly = true;

        private List<ExtraEntry>? _mounts;
        private List<ExtraEntry>? _minions;
        private List<ExtraEntry>? _fashion;
        private List<ExtraEntry>? _waymarks;

        public ExtraElementWindow(string name) : base(name)
        {
            Size = new Vector2(340, 480);
        }

        public override void Draw()
        {
            if (ExtraElement == null) return;

            if (ImGui.BeginTabBar("##ExtraKindTabs"))
            {
                DrawKindTab("Mounts", ExtraActionKind.Mount);
                DrawKindTab("Minions", ExtraActionKind.Minion);
                DrawKindTab("Fashion", ExtraActionKind.Fashion);
                DrawKindTab("Waymarks", ExtraActionKind.Waymark);
                ImGui.EndTabBar();
            }

            _syncTab = false;

            ImGui.Spacing();
            DrawTextDisplayOptions(ref ExtraElement.DrawText, ref ExtraElement.DrawTextOnlyWhenSelected);

            ImGui.NewLine();
            ExtraElement.Border.Draw();
        }

        private void DrawKindTab(string label, ExtraActionKind kind)
        {
            ImGuiTabItemFlags flags = (_syncTab && _activeTab == kind) ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
            if (!ImGui.BeginTabItem(label, flags)) return;

            _activeTab = kind;

            if (kind != ExtraActionKind.Waymark)
            {
                float availW = ImGui.GetContentRegionAvail().X;
                ImGui.PushItemWidth(availW - 74 * _scale);
                ImGui.InputTextWithHint($"##Search_{kind}", "Search...", ref _inputText, 100);
                ImGui.PopItemWidth();
                FocusIfNeeded();

                ImGui.SameLine(0, 8 * _scale);
                ImGui.Checkbox("Owned", ref _ownedOnly);
            }

            List<ExtraEntry> entries = GetEntries(kind);
            string filter = _inputText.Trim();
            bool hasFilter = filter.Length > 0 && kind != ExtraActionKind.Waymark;

            ImGui.BeginChild($"##ExtraList_{kind}", new Vector2(-1, 195 * _scale), true);
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    ExtraEntry entry = entries[i];
                    if (hasFilter && !entry.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (kind != ExtraActionKind.Waymark && _ownedOnly && !IsOwned(kind, entry.Id))
                        continue;

                    bool selected = ExtraElement!.Kind == kind && ExtraElement.TargetID == entry.Id;
                    ImGui.PushID((int)entry.Id);

                    ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(entry.IconId);
                    if (texture != null)
                    {
                        ImGui.Image(texture.GetWrapOrEmpty().Handle, new Vector2(24 * _scale));
                        ImGui.SameLine(0, 8 * _scale);
                    }

                    if (ImGui.Selectable(entry.Name, selected, ImGuiSelectableFlags.None, new Vector2(0, 24 * _scale)))
                    {
                        ExtraElement.Kind = kind;
                        ExtraElement.TargetID = entry.Id;
                        ExtraElement.Name = entry.Name;
                        ExtraElement.IconID = entry.IconId;
                    }

                    ImGui.PopID();
                }
            }
            ImGui.EndChild();

            ImGui.EndTabItem();
        }

        private List<ExtraEntry> GetEntries(ExtraActionKind kind)
        {
            switch (kind)
            {
                case ExtraActionKind.Mount:
                    if (_mounts == null)
                    {
                        _mounts = new List<ExtraEntry>();
                        ExcelSheet<Mount>? sheet = Plugin.DataManager.GetExcelSheet<Mount>();
                        if (sheet != null)
                        {
                            foreach (Mount row in sheet)
                            {
                                string name = row.Singular.ToString();
                                if (row.Icon == 0 || string.IsNullOrWhiteSpace(name)) continue;
                                _mounts.Add(new ExtraEntry(row.RowId, Capitalize(name), row.Icon));
                            }
                            _mounts.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                        }
                    }
                    return _mounts;

                case ExtraActionKind.Minion:
                    if (_minions == null)
                    {
                        _minions = new List<ExtraEntry>();
                        ExcelSheet<Companion>? sheet = Plugin.DataManager.GetExcelSheet<Companion>();
                        if (sheet != null)
                        {
                            foreach (Companion row in sheet)
                            {
                                string name = row.Singular.ToString();
                                if (row.Icon == 0 || string.IsNullOrWhiteSpace(name)) continue;
                                _minions.Add(new ExtraEntry(row.RowId, Capitalize(name), row.Icon));
                            }
                            _minions.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                        }
                    }
                    return _minions;

                case ExtraActionKind.Fashion:
                    if (_fashion == null)
                    {
                        _fashion = new List<ExtraEntry>();
                        ExcelSheet<Ornament>? sheet = Plugin.DataManager.GetExcelSheet<Ornament>();
                        if (sheet != null)
                        {
                            foreach (Ornament row in sheet)
                            {
                                string name = row.Singular.ToString();
                                if (row.Icon == 0 || string.IsNullOrWhiteSpace(name)) continue;
                                _fashion.Add(new ExtraEntry(row.RowId, Capitalize(name), row.Icon));
                            }
                            _fashion.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                        }
                    }
                    return _fashion;

                case ExtraActionKind.Waymark:
                    if (_waymarks == null)
                    {
                        _waymarks = new List<ExtraEntry>();
                        ExcelSheet<Lumina.Excel.Sheets.FieldMarker>? sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.FieldMarker>();
                        if (sheet != null)
                        {
                            foreach (Lumina.Excel.Sheets.FieldMarker row in sheet)
                            {
                                string name = row.Name.ToString();
                                if (row.UiIcon == 0 || string.IsNullOrWhiteSpace(name)) continue;
                                // ActionType.FieldMarker uses the FieldMarker sheet RowId directly (0..7 for A..4)
                                _waymarks.Add(new ExtraEntry(row.RowId, name, row.UiIcon));
                            }
                        }
                    }
                    return _waymarks;

                default:
                    return new List<ExtraEntry>();
            }
        }

        private static unsafe bool IsOwned(ExtraActionKind kind, uint id)
        {
            PlayerState* ps = PlayerState.Instance();
            UIState* ui = UIState.Instance();
            if (ps == null && ui == null) return true;

            try
            {
                return kind switch
                {
                    ExtraActionKind.Mount => ps != null && ps->IsMountUnlocked(id),
                    ExtraActionKind.Minion => ui != null && ui->IsCompanionUnlocked(id),
                    ExtraActionKind.Fashion => ps != null && ps->IsOrnamentUnlocked(id),
                    _ => true,
                };
            }
            catch
            {
                return true;
            }
        }

        private static string Capitalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return char.ToUpper(s[0], CultureInfo.InvariantCulture) + s[1..];
        }
    }
}
