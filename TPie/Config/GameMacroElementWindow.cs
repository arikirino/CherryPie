using Dalamud.Interface;
using Dalamud.Interface.Internal;
using DelvUI.Helpers;
using Dalamud.Bindings.ImGui;
using System.Numerics;
using System.Text.RegularExpressions;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using TPie.Helpers;
using TPie.Models.Elements;

namespace TPie.Config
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
            DrawHelper.SetTooltip("Press Enter to add multiple lines of text on the button.");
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

            // icon id
            ImGui.PushItemWidth(154 * _scale);
            string str = _iconInputText;
            if (ImGui.InputText("Icon ID ##GameMacro", ref str, 100, ImGuiInputTextFlags.CharsDecimal))
            {
                _iconInputText = Regex.Replace(str, @"[^\d]", "");

                try
                {
                    GameMacroElement.IconID = uint.Parse(_iconInputText);
                }
                catch
                {
                    GameMacroElement.IconID = 0;
                }
            }
            ImGui.PopItemWidth();

            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button("\uf2f9"))
            {
                GameMacroElement.IconID = 66001;
                _iconInputText = "66001";
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Reset to default");

            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button(FontAwesomeIcon.Search.ToIconString()))
            {
                Plugin.ShowIconBrowserWindow(GameMacroElement.IconID, (iconId) =>
                {
                    GameMacroElement.IconID = iconId;
                    _iconInputText = $"{iconId}";
                });
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Search ");

            ImGui.NewLine();

            // icon
            if (GameMacroElement.IconID > 0)
            {
                ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(GameMacroElement.IconID);
                if (texture != null)
                {
                    ImGui.SetCursorPosX(110 * _scale);
                    ImGui.Image(texture.GetWrapOrEmpty().Handle, new Vector2(80 * _scale));
                }
            }

            // draw text
            ImGui.NewLine();
            ImGui.Checkbox("Draw Text", ref GameMacroElement.DrawText);

            if (GameMacroElement.DrawText)
            {
                ImGui.SameLine();
                ImGui.Checkbox("Only When Selected", ref GameMacroElement.DrawTextOnlyWhenSelected);
            }

            // border
            ImGui.NewLine();
            GameMacroElement.Border.Draw();
        }
    }
}
