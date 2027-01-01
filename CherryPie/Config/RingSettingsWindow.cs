using Dalamud.Interface;
using Dalamud.Interface.Internal;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using DelvUI.Helpers;
using Dalamud.Bindings.ImGui;
using System;
using System.Numerics;
using System.Text.RegularExpressions;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using CherryPie.Helpers;
using CherryPie.Models;
using CherryPie.Models.Elements;

namespace CherryPie.Config
{
    public class RingSettingsWindow : Window
    {
        private Ring? _ring = null;
        public Ring? Ring
        {
            get => _ring;
            set
            {
                _selectedIndex = -1;
                _ring?.EndPreview();
                _ring = value;
            }
        }

        private int _selectedIndex = -1;
        private bool _previewOnLeft = false;
        private float _previewOffsetY = 0f;
        private float _scale => ImGuiHelpers.GlobalScale;
        private static readonly string[] _layoutNames = { "Pie (Radial)", "Grid (Dropdown)" };
        private static readonly string[] _positionNames = { "Default (Global)", "At Cursor", "Set Position" };

        private Vector2 _windowPos = Vector2.Zero;
        public Vector2 LastWindowSize { get; private set; } = new Vector2(480, 580);
        private Vector2 ItemWindowPos => _windowPos + new Vector2(LastWindowSize.X + 10 * _scale, 0);

        public void SetPreviewPlacement(bool previewOnLeft, float previewOffsetY)
        {
            _previewOnLeft = previewOnLeft;
            _previewOffsetY = previewOffsetY;
        }

        public RingSettingsWindow(string name) : base(name)
        {
            Flags = ImGuiWindowFlags.NoCollapse;
            Size = new Vector2(480, 580);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(400, 420),
                MaximumSize = new Vector2(1200, 1200)
            };

            PositionCondition = ImGuiCond.Appearing;
        }

        public override void PreDraw()
        {
            DrawHelper.PushAccentColors();

            if (Ring == null || !Plugin.Settings.Rings.Contains(Ring))
            {
                IsOpen = false;
            }
        }

        public override void PostDraw()
        {
            DrawHelper.PopAccentColors();
        }

        public override void Draw()
        {
            if (Ring == null) return;

            _windowPos = ImGui.GetWindowPos();

            // ring preview (stays anchored right beside Menu Settings without jumping)
            float marginX = 20f * _scale;
            Vector2 winSize = ImGui.GetWindowSize();
            LastWindowSize = winSize;
            float halfW = Ring.GetPreviewHalfWidth();
            float previewX = _previewOnLeft
                ? _windowPos.X - marginX - halfW
                : _windowPos.X + winSize.X + marginX + halfW;
            Vector2 ringCenter = new Vector2(previewX, _windowPos.Y + winSize.Y * 0.5f + _previewOffsetY);
            Ring.Preview(ringCenter);

            // info (auto-sized, zero scrollbar)
            DrawHelper.BeginSection();
            {
                float fieldW = MathF.Max(180f * _scale, ImGui.GetContentRegionAvail().X - 106f * _scale);
                ImGui.PushItemWidth(fieldW);

                if (ImGui.InputText("Name ##Ring_Info_Name", ref Ring.Name, 100))
                {
                    WotsitHelper.Instance?.Update();
                }

                int layoutIndex = (int)Ring.LayoutMode;
                if (ImGui.Combo("Layout ##Ring_Info_Layout", ref layoutIndex, _layoutNames, _layoutNames.Length))
                {
                    Ring.LayoutMode = (RingLayoutMode)layoutIndex;
                }

                Vector3 color = new Vector3(Ring.Color.X, Ring.Color.Y, Ring.Color.Z);
                if (ImGui.ColorEdit3("Color ##Ring_Info_Color", ref color))
                {
                    Ring.Color = new Vector4(color.X, color.Y, color.Z, 1);
                }
                ImGui.PopItemWidth();

                if (ImGui.Button(Ring.KeyBind.Description(), new Vector2(fieldW, 24 * _scale)))
                {
                    Plugin.ShowKeyBindWindow(ImGui.GetMousePos(), Ring);
                }

                ImGui.SameLine();
                ImGui.Text("Keybind");

                float halfFieldW = MathF.Max(80f * _scale, (fieldW - 70f * _scale) * 0.5f);
                if (Ring.LayoutMode == RingLayoutMode.Radial)
                {
                    ImGui.PushItemWidth(halfFieldW);
                    ImGui.DragFloat("Radius ##Ring_Info_Radius", ref Ring.Radius, 1, 150, 500);

                    ImGui.SameLine();
                    ImGui.DragFloat("Rotation ##Ring_Info_Rotation", ref Ring.Rotation, .5f, -359, 359);
                    ImGui.PopItemWidth();
                }
                else
                {
                    ImGui.PushItemWidth(halfFieldW);
                    ImGui.DragInt("Columns ##Ring_Info_Cols", ref Ring.GridColumns, 0.1f, 1, 12);

                    ImGui.SameLine();
                    ImGui.DragFloat("Spacing ##Ring_Info_Pad", ref Ring.GridPadding, 0.5f, 0, 32, "%.0fpx");
                    ImGui.PopItemWidth();
                }

                ImGui.PushItemWidth(fieldW);
                ImGui.DragFloat2("Items Size ##Ring_Info_ItemSize", ref Ring.ItemSize, 1, 10, 500);

                int posModeIndex = (int)Ring.PositionMode;
                if (ImGui.Combo("Position ##Ring_Info_Position", ref posModeIndex, _positionNames, _positionNames.Length))
                {
                    Ring.PositionMode = (RingPositionMode)posModeIndex;
                }
                DrawHelper.SetTooltip("Default uses General settings");

                if (Ring.PositionMode == RingPositionMode.SetPosition)
                {
                    ImGui.DragFloat2("Offset ##Ring_Info_PosOffset", ref Ring.PositionOffset, 0.5f, -4000, 4000);
                    DrawHelper.SetTooltip("(0,0) is screen center");
                }
                ImGui.PopItemWidth();

                if (Ring.PositionMode == RingPositionMode.SetPosition && Ring.LayoutMode == RingLayoutMode.Radial)
                {
                    ImGui.Checkbox("Center Cursor ##Ring_Info_AutoCenter", ref Ring.AutoCenterCursor);
                    DrawHelper.SetTooltip("Move cursor to ring center on open");
                }
                else if (Ring.PositionMode == RingPositionMode.AtCursor && Ring.LayoutMode == RingLayoutMode.Grid)
                {
                    ImGui.Checkbox("Center Grid on Cursor ##Ring_Info_GridCenter", ref Ring.GridCenterAtCursor);
                    DrawHelper.SetTooltip("Center grid on cursor instead of beside it");
                }

                if (Ring.LayoutMode == RingLayoutMode.Radial)
                {
                    ImGui.Checkbox("Line", ref Ring.DrawLine);
                    ImGui.SameLine();
                }

                ImGui.Checkbox("Selection Background", ref Ring.DrawSelectionBackground);

                ImGui.SameLine();
                ImGui.Checkbox("Tooltips", ref Ring.ShowTooltips);
                DrawHelper.SetTooltip("Show item name on hover");

                if (Ring.KeyBind.Toggle)
                {
                    if (Ring.LayoutMode == RingLayoutMode.Grid)
                    {
                        ImGui.Checkbox("Close on click", ref Ring.GridCloseOnClick);
                        DrawHelper.SetTooltip("Off: stays open until Escape or keybind");
                    }
                    else
                    {
                        ImGui.Checkbox("Only execute actions on click", ref Ring.PreventActionOnClose);
                        DrawHelper.SetTooltip("Don't run hovered item on close");
                    }
                }
                else
                {
                    ImGui.Checkbox("Quick-cast on key release", ref Ring.QuickCastOnRelease);
                    DrawHelper.SetTooltip("Run hovered item on key release");
                }
            }
            DrawHelper.EndSection();

            ImGui.Spacing();

            // items
            var flags = ImGuiTableFlags.RowBg |
                ImGuiTableFlags.BordersOuter |
                ImGuiTableFlags.BordersInnerH |
                ImGuiTableFlags.ScrollY |
                ImGuiTableFlags.SizingStretchProp;

            Vector2 avail = ImGui.GetContentRegionAvail();
            float tableW = MathF.Max(200f * _scale, avail.X - 34f * _scale);
            float tableH = MathF.Max(140f * _scale, avail.Y);

            bool showQuickCol = Ring.LayoutMode == RingLayoutMode.Radial;
            int colCount = showQuickCol ? 4 : 3;

            DrawHelper.PushTableStyle();
            if (ImGui.BeginTable("##Item_Table", colCount, flags, new Vector2(tableW, tableH)))
            {
                ImGui.TableSetupColumn("Type", ImGuiTableColumnFlags.WidthStretch, 0.35f);
                ImGui.TableSetupColumn("Icon", ImGuiTableColumnFlags.WidthFixed, 30 * _scale);
                ImGui.TableSetupColumn("Description", ImGuiTableColumnFlags.WidthStretch, 1.0f);
                if (showQuickCol)
                {
                    ImGui.TableSetupColumn("Quick", ImGuiTableColumnFlags.WidthFixed, 42 * _scale);
                }

                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableHeadersRow();

                for (int i = 0; i < Ring.Items.Count; i++)
                {
                    RingElement item = Ring.Items[i];

                    ImGui.PushID(i);
                    ImGui.TableNextRow(ImGuiTableRowFlags.None, 28 * _scale);

                    // type
                    if (ImGui.TableSetColumnIndex(0))
                    {
                        if (ImGui.Selectable(item.UserFriendlyName(), _selectedIndex == i, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowItemOverlap, new Vector2(0, 24 * _scale)))
                        {
                            _selectedIndex = i;
                            if (item is not SpacerElement)
                            {
                                ShowEditItemWindow();
                            }
                        }

                        if (ImGui.BeginPopupContextItem($"##ItemCtx_{i}"))
                        {
                            if (item is not SpacerElement && ImGui.MenuItem("Edit"))
                            {
                                _selectedIndex = i;
                                ShowEditItemWindow();
                            }

                            if (ImGui.MenuItem("Duplicate"))
                            {
                                int dupIdx = Ring.DuplicateItem(i);
                                if (dupIdx >= 0) _selectedIndex = dupIdx;
                            }

                            if (ImGui.MenuItem("Delete"))
                            {
                                Ring.RemoveItem(i);
                                if (_selectedIndex == i) _selectedIndex = -1;
                                else if (_selectedIndex > i) _selectedIndex--;
                            }

                            ImGui.EndPopup();
                        }
                    }

                    // icon
                    if (ImGui.TableSetColumnIndex(1))
                    {
                        DrawHelper.DrawElementIconInLayout(item, new Vector2(24 * _scale));
                    }

                    // description
                    if (ImGui.TableSetColumnIndex(2))
                    {
                        ImGui.AlignTextToFramePadding();
                        bool valid = item.IsValid();
                        Vector4 c = valid ? Vector4.One : new(1, 0, 0, 1);
                        ImGui.TextColored(c, item.Description());

                        if (!valid)
                        {
                            DrawHelper.SetTooltip(item.InvalidReason());
                        }
                    }

                    // quick action (Pie mode only)
                    if (showQuickCol && ImGui.TableSetColumnIndex(3))
                    {
                        if (item is not NestedRingElement && item is not SpacerElement)
                        {
                            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 8 * _scale);

                            bool active = Ring.QuickActionIndex == i;
                            if (ImGui.Checkbox("", ref active))
                            {
                                Ring.QuickActionIndex = active ? i : -1;
                            }
                        }
                    }

                    ImGui.PopID();
                }

                ImGui.EndTable();
            }
            DrawHelper.PopTableStyle();

            ImGui.SameLine();
            ImGui.BeginGroup();
            {
                ImGui.PushFont(UiBuilder.IconFont);
                if (ImGui.Button(FontAwesomeIcon.Plus.ToIconString()))
                {
                    ImGui.OpenPopup("##CherryPie_Add_Item_Menu");
                }
                ImGui.PopFont();
                DrawHelper.SetTooltip("Add");

                if (_selectedIndex >= 0 && _selectedIndex < Ring.Items.Count)
                {
                    if (Ring.Items[_selectedIndex] is not SpacerElement)
                    {
                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.Pen.ToIconString()))
                        {
                            ShowEditItemWindow();
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Edit");
                    }

                    ImGui.PushFont(UiBuilder.IconFont);
                    if (ImGui.Button(FontAwesomeIcon.Copy.ToIconString()))
                    {
                        int dupIdx = Ring.DuplicateItem(_selectedIndex);
                        if (dupIdx >= 0) _selectedIndex = dupIdx;
                    }
                    ImGui.PopFont();
                    DrawHelper.SetTooltip("Duplicate");

                    ImGui.PushFont(UiBuilder.IconFont);
                    if (ImGui.Button(FontAwesomeIcon.Trash.ToIconString()))
                    {
                        Ring.RemoveItem(_selectedIndex);
                        _selectedIndex = -1;
                    }
                    ImGui.PopFont();
                    DrawHelper.SetTooltip("Delete");
                }
            }
            ImGui.EndGroup();

            DrawAddItemMenu();
        }

        private void DrawAddItemMenu()
        {
            if (Ring == null) return;

            ImGui.SetNextWindowSize(new(166 * _scale, 198 * _scale));

            if (ImGui.BeginPopup("##CherryPie_Add_Item_Menu"))
            {
                RingElement? elementToAdd = null;

                if (ImGui.Selectable("Action"))
                {
                    elementToAdd = new ActionElement();
                }

                if (ImGui.Selectable("Item"))
                {
                    elementToAdd = new ItemElement();
                }

                if (ImGui.Selectable("Gear Set"))
                {
                    elementToAdd = new GearSetElement();
                }

                if (ImGui.Selectable("Command"))
                {
                    elementToAdd = new CommandElement();
                }

                if (ImGui.Selectable("Game Macro"))
                {
                    elementToAdd = new GameMacroElement();
                }

                if (ImGui.Selectable("Emote"))
                {
                    elementToAdd = new EmoteElement();
                }

                if (ImGui.Selectable("Mount / Minion / Waymark"))
                {
                    elementToAdd = new ExtraElement();
                }

                if (ImGui.Selectable("Nested Menu"))
                {
                    elementToAdd = new NestedRingElement();
                }

                if (Ring.LayoutMode == RingLayoutMode.Grid && ImGui.Selectable("Spacer"))
                {
                    elementToAdd = new SpacerElement();
                }

                if (elementToAdd != null)
                {
                    if (Ring.Items.Count > 0 && _selectedIndex >= 0 && _selectedIndex < Ring.Items.Count - 1)
                    {
                        Ring.Items.Insert(_selectedIndex + 1, elementToAdd);
                        _selectedIndex++;
                    }
                    else
                    {
                        Ring.Items.Add(elementToAdd);
                        _selectedIndex = Ring.Items.Count - 1;
                    }

                    if (elementToAdd is not SpacerElement)
                    {
                        ShowEditItemWindow();
                    }
                    else
                    {
                        Settings.Save(Plugin.Settings);
                    }
                }

                ImGui.EndPopup();
            }
        }

        private void ShowEditItemWindow()
        {
            if (Ring == null || _selectedIndex < 0 || _selectedIndex >= Ring.Items.Count) return;

            RingElement element = Ring.Items[_selectedIndex];
            Plugin.ShowElementWindow(ItemWindowPos, Ring, element);
        }

        public override void OnClose()
        {
            Ring = null;
            _selectedIndex = -1;
            _previewOnLeft = false;
            _previewOffsetY = 0f;

            Settings.Save(Plugin.Settings);
        }
    }
}
