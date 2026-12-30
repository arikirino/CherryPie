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
using TPie.Helpers;
using TPie.Models;
using TPie.Models.Elements;

namespace TPie.Config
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
        private float _scale => ImGuiHelpers.GlobalScale;
        private static readonly string[] _layoutNames = { "Radial", "Grid (Dropdown)" };

        private Vector2 _windowPos = Vector2.Zero;
        private Vector2 ItemWindowPos => _windowPos + new Vector2(450 * _scale, 0);

        public RingSettingsWindow(string name) : base(name)
        {
            Flags = ImGuiWindowFlags.NoCollapse;
            Size = new Vector2(480, 580);
            SizeCondition = ImGuiCond.FirstUseEver;

            PositionCondition = ImGuiCond.Appearing;
        }

        public override void PreDraw()
        {
            if (Ring == null || !Plugin.Settings.Rings.Contains(Ring))
            {
                IsOpen = false;
            }
        }

        public override void Draw()
        {
            if (Ring == null) return;

            _windowPos = ImGui.GetWindowPos();

            // ring preview
            Vector2 margin = new Vector2(20 * _scale);
            Vector2 winSize = ImGui.GetWindowSize();
            float previewOffsetX = Ring.LayoutMode == RingLayoutMode.Grid
                ? MathF.Max(120f, (Math.Clamp(Ring.GridColumns, 1, Math.Max(1, Ring.Items.Count)) * (Ring.ItemSize.X + Ring.GridPadding)) * 0.5f + 24f)
                : Ring.Radius;
            Vector2 ringCenter = _windowPos + new Vector2(winSize.X + previewOffsetX + margin.X, winSize.Y / 2f);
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
                ImGui.PopItemWidth();

                if (Ring.LayoutMode == RingLayoutMode.Radial)
                {
                    ImGui.Checkbox("Line", ref Ring.DrawLine);
                    ImGui.SameLine();
                }

                ImGui.Checkbox("Selection Background", ref Ring.DrawSelectionBackground);

                ImGui.SameLine();
                ImGui.Checkbox("Tooltips", ref Ring.ShowTooltips);
                DrawHelper.SetTooltip("This will show a tooltip with a description of an element when hovering on top of it.");

                if (Ring.KeyBind.Toggle)
                {
                    if (Ring.LayoutMode == RingLayoutMode.Grid)
                    {
                        ImGui.Checkbox("Close on click", ref Ring.GridCloseOnClick);
                        DrawHelper.SetTooltip("When disabled, clicking items keeps the grid open until you press Escape or the keybind again.");
                    }
                    else
                    {
                        ImGui.Checkbox("Only execute actions on click", ref Ring.PreventActionOnClose);
                        DrawHelper.SetTooltip("When enabled, hovering on a item and closing the ring will not execute the hovered action.");
                    }
                }
            }
            DrawHelper.EndSection();

            ImGui.Spacing();

            // items
            var flags = ImGuiTableFlags.RowBg |
                ImGuiTableFlags.Borders |
                ImGuiTableFlags.BordersOuter |
                ImGuiTableFlags.BordersInner |
                ImGuiTableFlags.ScrollY |
                ImGuiTableFlags.SizingFixedSame;

            Vector2 avail = ImGui.GetContentRegionAvail();
            float tableW = MathF.Max(200f * _scale, avail.X - 34f * _scale);
            float tableH = MathF.Max(140f * _scale, avail.Y);

            if (ImGui.BeginTable("##Item_Table", 4, flags, new Vector2(tableW, tableH)))
            {
                ImGui.TableSetupColumn("Type", ImGuiTableColumnFlags.WidthStretch, 22, 0);
                ImGui.TableSetupColumn("Icon", ImGuiTableColumnFlags.WidthStretch, 8, 1);
                ImGui.TableSetupColumn("Description", ImGuiTableColumnFlags.WidthStretch, 46, 2);
                ImGui.TableSetupColumn("Quick Action", ImGuiTableColumnFlags.WidthStretch, 24, 3);

                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableHeadersRow();

                for (int i = 0; i < Ring.Items.Count; i++)
                {
                    RingElement item = Ring.Items[i];

                    ImGui.PushID(i);
                    ImGui.TableNextRow(ImGuiTableRowFlags.None, 28);

                    // type
                    if (ImGui.TableSetColumnIndex(0))
                    {
                        if (ImGui.Selectable(item.UserFriendlyName(), _selectedIndex == i, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowItemOverlap, new Vector2(0, 24)))
                        {
                            _selectedIndex = i;
                            ShowEditItemWindow();
                        }
                    }

                    // icon
                    if (ImGui.TableSetColumnIndex(1))
                    {
                        ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(item.IconID, item.isHQ());
                        if (texture != null)
                        {
                            ImGui.Image(texture.GetWrapOrEmpty().Handle, new Vector2(24));
                        }
                    }

                    // description
                    if (ImGui.TableSetColumnIndex(2))
                    {
                        bool valid = item.IsValid();
                        Vector4 c = valid ? Vector4.One : new(1, 0, 0, 1);
                        ImGui.TextColored(c, item.Description());

                        if (!valid)
                        {
                            DrawHelper.SetTooltip(item.InvalidReason());
                        }
                    }

                    // quick action
                    if (ImGui.TableSetColumnIndex(3))
                    {
                        if (item is not NestedRingElement)
                        {
                            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 25);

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

            ImGui.SameLine();
            ImGui.BeginGroup();
            {
                ImGui.PushFont(UiBuilder.IconFont);
                if (ImGui.Button(FontAwesomeIcon.Plus.ToIconString()))
                {
                    ImGui.OpenPopup("##TPie_Add_Item_Menu");
                }
                ImGui.PopFont();
                DrawHelper.SetTooltip("Add");

                if (_selectedIndex >= 0)
                {
                    ImGui.PushFont(UiBuilder.IconFont);
                    if (ImGui.Button(FontAwesomeIcon.Pen.ToIconString()))
                    {
                        ShowEditItemWindow();
                    }
                    ImGui.PopFont();
                    DrawHelper.SetTooltip("Edit");

                    ImGui.PushFont(UiBuilder.IconFont);
                    if (ImGui.Button(FontAwesomeIcon.Trash.ToIconString()))
                    {
                        Ring.Items.RemoveAt(_selectedIndex);

                        if (Ring.QuickActionIndex == _selectedIndex)
                        {
                            Ring.QuickActionIndex = -1;
                        }

                        _selectedIndex = -1;
                    }
                    ImGui.PopFont();
                    DrawHelper.SetTooltip("Delete");

                    int count = Ring.Items.Count;
                    if (count > 0 && _selectedIndex >= 0)
                    {
                        ImGui.Spacing();
                        ImGui.Spacing();
                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.ArrowUp.ToIconString()))
                        {
                            var tmp = Ring.Items[_selectedIndex];
                            bool moveQuickActionIndex = _selectedIndex == Ring.QuickActionIndex;

                            if (_selectedIndex == 0)
                            {
                                Ring.Items.Remove(tmp);
                                Ring.Items.Add(tmp);
                                _selectedIndex = count - 1;
                            }
                            else
                            {
                                Ring.Items[_selectedIndex] = Ring.Items[_selectedIndex - 1];
                                Ring.Items[_selectedIndex - 1] = tmp;
                                _selectedIndex--;
                            }

                            if (moveQuickActionIndex)
                            {
                                Ring.QuickActionIndex = _selectedIndex;
                            }
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Move up");

                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.ArrowDown.ToIconString()))
                        {
                            var tmp = Ring.Items[_selectedIndex];
                            bool moveQuickActionIndex = _selectedIndex == Ring.QuickActionIndex;

                            if (_selectedIndex == count - 1)
                            {
                                Ring.Items.Remove(tmp);
                                Ring.Items.Insert(0, tmp);
                                _selectedIndex = 0;
                            }
                            else
                            {
                                Ring.Items[_selectedIndex] = Ring.Items[_selectedIndex + 1];
                                Ring.Items[_selectedIndex + 1] = tmp;
                                _selectedIndex++;
                            }

                            if (moveQuickActionIndex)
                            {
                                Ring.QuickActionIndex = _selectedIndex;
                            }
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Move down");
                    }
                }
            }
            ImGui.EndGroup();

            DrawAddItemMenu();
        }

        private void DrawAddItemMenu()
        {
            if (Ring == null) return;

            ImGui.SetNextWindowSize(new(94 * _scale, 150 * _scale));

            if (ImGui.BeginPopup("##TPie_Add_Item_Menu"))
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

                if (ImGui.Selectable("Nested Ring"))
                {
                    elementToAdd = new NestedRingElement();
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

                    ShowEditItemWindow();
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

            Settings.Save(Plugin.Settings);
        }
    }
}
