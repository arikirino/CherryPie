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
    public class GameMacroElementWindow : RingElementWindow
    {
        private GameMacroElement? _gameMacroElement = null;
        public GameMacroElement? GameMacroElement
        {
            get => _gameMacroElement;
            set
            {
                _gameMacroElement = value;

                _inputText = value != null ? value.Name : "";
                _macroId = value != null ? value.Identifier : 0;
                _iconInputText = value != null ? $"{value.IconID}" : "";
            }
        }

        protected override RingElement? Element
        {
            get => GameMacroElement;
            set => GameMacroElement = value is GameMacroElement o ? o : null;
        }

        protected int _macroId = 0;
        protected string _iconInputText = "";

        private string[] _macroIds = null!;

        public GameMacroElementWindow(string name) : base(name)
        {
            _macroIds = new string[100];
            for (int i = 0; i < 100; i++)
            {
                _macroIds[i] = $"{i}";
            }
        }

        public override void Draw()
        {
            if (GameMacroElement == null) return;

            ImGui.PushItemWidth(210 * _scale);

            // name (multiline supported)
            FocusIfNeeded();
            float multiH = ImGui.GetTextLineHeight() * 2.4f + 8f * _scale;
            if (ImGui.InputTextMultiline("Name ##GameMacro", ref _inputText, 200, new Vector2(210 * _scale, multiH)))
            {
                GameMacroElement.Name = _inputText;
            }
            DrawHelper.SetTooltip("Enter adds a new line");
            ImGui.PopItemWidth();

            // id
            ImGui.PushItemWidth(100 * _scale);
            if (ImGui.Combo("ID", ref _macroId, _macroIds, _macroIds.Length))
            {
                GameMacroElement.Identifier = _macroId;
            }
            ImGui.PopItemWidth();

            ImGui.SameLine();
            ImGui.Checkbox("Shared", ref GameMacroElement.IsShared);

            ImGui.Spacing();

            DrawIconPickerSection(GameMacroElement, 66001, ref _iconInputText, "GameMacro");

            // draw text
            ImGui.Spacing();
            DrawTextDisplayOptions(ref GameMacroElement.DrawText, ref GameMacroElement.DrawTextOnlyWhenSelected);

            // border
            ImGui.NewLine();
            GameMacroElement.Border.Draw();
        }

        protected override void OnGameIconSelected(uint iconId)
        {
            _iconInputText = $"{iconId}";
        }
    }
}
