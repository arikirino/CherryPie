using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Bindings.ImGui;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using CherryPie.Helpers;
using CherryPie.Models;
using CherryPie.Models.Elements;

namespace CherryPie.Config
{
    public abstract class RingElementWindow : Window
    {
        public Ring? Ring = null;

        protected abstract RingElement? Element { get; set; }

        protected string _inputText = "";
        protected bool _needsFocus = false;
        protected float _scale => ImGuiHelpers.GlobalScale;

        public RingElementWindow(string name) : base(name)
        {
            Flags = ImGuiWindowFlags.NoCollapse;
            Size = new Vector2(320, 460);
            SizeCondition = ImGuiCond.FirstUseEver;

            PositionCondition = ImGuiCond.Appearing;
        }

        public override void OnOpen()
        {
            _needsFocus = true;
        }

        public override void OnClose()
        {
            Element = null;
        }

        protected void FocusIfNeeded()
        {
            if (_needsFocus)
            {
                ImGui.SetKeyboardFocusHere(0);
                _needsFocus = false;
            }
        }

        protected void DrawIconPickerSection(RingElement element, uint defaultIconId, ref string iconInputText, string idSuffix)
        {
            if (element.IconType == IconSource.Game)
            {
                ImGui.PushItemWidth(154 * _scale);
                string str = iconInputText;
                if (ImGui.InputText($"Icon ID ##{idSuffix}", ref str, 100, ImGuiInputTextFlags.CharsDecimal))
                {
                    iconInputText = Regex.Replace(str, @"[^\d]", "");
                    element.IconID = uint.TryParse(iconInputText, out uint parsedIcon) ? parsedIcon : 0;
                }
                ImGui.PopItemWidth();
            }
            else
            {
                string label = element.IconType switch
                {
                    IconSource.Dalamud => $"Dalamud: {(FontAwesomeIcon)element.FontAwesomeIconId}",
                    IconSource.Plugin => $"Plugin: {element.CustomIconPath}",
                    IconSource.Custom => $"Custom: {Path.GetFileNameWithoutExtension(element.CustomIconPath)}",
                    _ => "Icon"
                };

                ImGui.PushItemWidth(154 * _scale);
                ImGui.BeginDisabled();
                ImGui.InputText($"##IconLabel_{idSuffix}", ref label, 128, ImGuiInputTextFlags.ReadOnly);
                ImGui.EndDisabled();
                ImGui.PopItemWidth();
            }

            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button($"\uf2f9##ResetIcon_{idSuffix}"))
            {
                element.IconType = IconSource.Game;
                element.IconID = defaultIconId;
                element.FontAwesomeIconId = 0;
                element.CustomIconPath = "";
                element.IconColor = Vector4.One;
                iconInputText = $"{defaultIconId}";
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Reset to default");

            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button($"{FontAwesomeIcon.Search.ToIconString()}##PickIcon_{idSuffix}"))
            {
                Plugin.ShowIconBrowserWindow(element, selection =>
                {
                    selection.ApplyTo(element);
                    if (selection.Type == IconSource.Game)
                    {
                        OnGameIconSelected(selection.GameIconId);
                    }
                });
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Pick icon");

            if (element.IconType == IconSource.Dalamud)
            {
                ImGui.SameLine();
                Vector4 col = element.IconColor;
                if (ImGui.ColorEdit4($"##IconTint_{idSuffix}", ref col, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaBar))
                {
                    element.IconColor = col;
                }
                DrawHelper.SetTooltip("Icon color");
            }

            ImGui.Spacing();

            // icon preview
            bool hasIcon = element.IconType switch
            {
                IconSource.Game => element.IconID > 0,
                IconSource.Dalamud => element.FontAwesomeIconId > 0,
                IconSource.Custom => !string.IsNullOrEmpty(element.CustomIconPath),
                IconSource.Plugin => !string.IsNullOrEmpty(element.CustomIconPath),
                _ => false
            };

            if (hasIcon)
            {
                ImGui.SetCursorPosX(110 * _scale);
                DrawHelper.DrawElementIconInLayout(element, new Vector2(80 * _scale));
            }
        }

        protected virtual void OnGameIconSelected(uint iconId) { }

        protected void DrawTextDisplayOptions(ref bool drawText, ref bool onlyWhenHovered)
        {
            ImGui.Checkbox("Draw Text", ref drawText);

            if (drawText)
            {
                ImGui.SameLine();
                ImGui.Checkbox("Only When Hovered", ref onlyWhenHovered);
            }

            if (Ring != null)
            {
                if (ImGui.SmallButton("Apply text setting to all in menu"))
                {
                    Ring.ApplyTextDisplayToAll(drawText, onlyWhenHovered);
                }
                DrawHelper.SetTooltip("Copy text settings to all items");
            }
        }

        public override void PreDraw()
        {
            DrawHelper.PushAccentColors();

            if (Ring != null)
            {
                Settings settings = Plugin.Settings;
                if (!settings.Rings.Contains(Ring))
                {
                    IsOpen = false;
                    return;
                }

                if (Element != null && !Ring.Items.Contains(Element))
                {
                    IsOpen = false;
                    return;
                }
            }
        }

        public override void PostDraw()
        {
            DrawHelper.PopAccentColors();
        }
    }
}
