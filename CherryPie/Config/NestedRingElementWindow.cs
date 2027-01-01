using Dalamud.Interface;
using Dalamud.Interface.Internal;
using DelvUI.Helpers;
using Dalamud.Bindings.ImGui;
using System.Numerics;
using System.Text.RegularExpressions;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using CherryPie.Helpers;
using CherryPie.Models.Elements;

namespace CherryPie.Config
{
    public class NestedRingElementWindow : RingElementWindow
    {
        private NestedRingElement? _nestedRingElement = null;
        public NestedRingElement? NestedRingElement
        {
            get => _nestedRingElement;
            set
            {
                _nestedRingElement = value;

                _inputText = value != null ? value.RingName : "";
                _iconInputText = value != null ? $"{value.IconID}" : "";
            }
        }

        protected override RingElement? Element
        {
            get => NestedRingElement;
            set => NestedRingElement = value is NestedRingElement o ? o : null;
        }

        protected string _commandInputText = "";
        protected string _iconInputText = "";

        public NestedRingElementWindow(string name) : base(name)
        {

        }

        public override void Draw()
        {
            if (NestedRingElement == null) return;

            ImGui.PushItemWidth(210 * _scale);

            // name
            FocusIfNeeded();
            if (ImGui.InputText("Ring Name ##NestedRing", ref _inputText, 100))
            {
                NestedRingElement.RingName = _inputText;
            }
            ImGui.PopItemWidth();

            // activation
            if (ImGui.RadioButton("Click to Activate", NestedRingElement.ClickToActivate))
            {
                NestedRingElement.ClickToActivate = true;
            }

            ImGui.SameLine();
            if (ImGui.RadioButton("Hover to Activate", !NestedRingElement.ClickToActivate))
            {
                NestedRingElement.ClickToActivate = false;
            }

            if (!NestedRingElement.ClickToActivate)
            {
                ImGui.PushItemWidth(182 * _scale);
                ImGui.DragFloat("Activation Time ##NestedRing", ref NestedRingElement.ActivationTime, 0.1f, 0.2f, 5f);
                ImGui.PopItemWidth();
                DrawHelper.SetTooltip("Hover delay in seconds");
            }

            // keep center
            ImGui.Checkbox("Keep Previous Ring Center", ref NestedRingElement.KeepCenter);

            ImGui.NewLine();

            DrawIconPickerSection(NestedRingElement, 66319, ref _iconInputText, "NestedRing");

            // draw text
            ImGui.NewLine();
            ImGui.Checkbox("Draw Text", ref NestedRingElement.DrawText);

            // border
            NestedRingElement.Border.Draw();
        }

        protected override void OnGameIconSelected(uint iconId)
        {
            _iconInputText = $"{iconId}";
        }
    }
}
