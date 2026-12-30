using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Bindings.ImGui;
using System.Numerics;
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
                DrawHelper.SetTooltip("Applies 'Draw Text' and 'Only When Hovered' to every button in this menu.");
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
