using Dalamud.Interface;
using DelvUI.Helpers;
using Dalamud.Bindings.ImGui;
using System;
using System.Numerics;
using System.Text.RegularExpressions;
using Dalamud.Interface.Textures;
using TPie.Helpers;
using TPie.Models.Elements;

namespace TPie.Config
{
    public class CommandElementWindow : RingElementWindow
    {
        private CommandElement? _commandElement = null;
        public CommandElement? CommandElement
        {
            get => _commandElement;
            set
            {
                _commandElement = value;

                _inputText = value != null ? value.Name : "";
                _commandInputText = value != null ? value.Command : "";
                _iconInputText = value != null ? $"{value.IconID}" : "";
                _lastCompletedFor = "\0";
                _completion = CommandCompletionResult.Empty;
                _selectedSuggestion = 0;
                _dismissedAutocomplete = false;
            }
        }

        protected override RingElement? Element
        {
            get => CommandElement;
            set => CommandElement = value is CommandElement o ? o : null;
        }

        protected string _commandInputText = "";
        protected string _iconInputText = "";

        private string _lastCompletedFor = "\0";
        private CommandCompletionResult _completion = CommandCompletionResult.Empty;
        private int _selectedSuggestion = 0;
        private bool _dismissedAutocomplete = false;
        private bool _refocusCommandInput = false;

        public CommandElementWindow(string name) : base(name)
        {
        }

        public override void Draw()
        {
            if (CommandElement == null) return;

            ImGui.PushItemWidth(210 * _scale);

            // name (multiline supported: press Enter for a second line on the icon)
            FocusIfNeeded();
            float multiH = ImGui.GetTextLineHeight() * 2.4f + 8f * _scale;
            if (ImGui.InputTextMultiline("Name ##Command", ref _inputText, 200, new Vector2(210 * _scale, multiH)))
            {
                CommandElement.Name = _inputText;
            }
            DrawHelper.SetTooltip("Press Enter to add multiple lines of text on the button.");

            // command with live autocomplete (supports multiple /commands, one per line)
            if (_refocusCommandInput)
            {
                ImGui.SetKeyboardFocusHere(0);
                _refocusCommandInput = false;
            }

            if (ImGui.InputTextMultiline("Command ##Command", ref _commandInputText, 512, new Vector2(210 * _scale, multiH)))
            {
                CommandElement.Command = _commandInputText;
                _dismissedAutocomplete = false;
            }
            DrawHelper.SetTooltip("Supports multiple slash commands (one per line).");

            bool commandFocused = ImGui.IsItemActive();
            ImGui.PopItemWidth();

            UpdateAndDrawAutocomplete(commandFocused);

            ImGui.Spacing();

            // icon id
            ImGui.PushItemWidth(154 * _scale);
            string str = _iconInputText;
            if (ImGui.InputText("Icon ID ##Command", ref str, 100, ImGuiInputTextFlags.CharsDecimal))
            {
                _iconInputText = Regex.Replace(str, @"[^\d]", "");

                if (uint.TryParse(_iconInputText, out uint parsedIcon))
                {
                    CommandElement.IconID = parsedIcon;
                }
                else
                {
                    CommandElement.IconID = 0;
                }
            }
            ImGui.PopItemWidth();

            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button("\uf2f9"))
            {
                CommandElement.IconID = 66001;
                _iconInputText = "66001";
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Reset to default");

            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button(FontAwesomeIcon.Search.ToIconString()))
            {
                Plugin.ShowIconBrowserWindow(CommandElement.IconID, (iconId) =>
                {
                    CommandElement.IconID = iconId;
                    _iconInputText = $"{iconId}";
                });
            }
            ImGui.PopFont();
            DrawHelper.SetTooltip("Search");

            ImGui.Spacing();

            // icon preview
            if (CommandElement.IconID > 0)
            {
                ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(CommandElement.IconID);
                if (texture != null)
                {
                    ImGui.SetCursorPosX(110 * _scale);
                    ImGui.Image(texture.GetWrapOrEmpty().Handle, new Vector2(80 * _scale));
                }
            }

            // draw text
            ImGui.Spacing();
            ImGui.Checkbox("Draw Text", ref CommandElement.DrawText);

            if (CommandElement.DrawText)
            {
                ImGui.SameLine();
                ImGui.Checkbox("Only When Selected", ref CommandElement.DrawTextOnlyWhenSelected);
            }

            // border
            ImGui.Spacing();
            CommandElement.Border.Draw();
        }

        private void UpdateAndDrawAutocomplete(bool commandFocused)
        {
            int lastNewLine = _commandInputText.LastIndexOf('\n');
            string activeLine = lastNewLine >= 0 ? _commandInputText[(lastNewLine + 1)..] : _commandInputText;

            if (_commandInputText != _lastCompletedFor)
            {
                _lastCompletedFor = _commandInputText;
                _completion = CommandCompleter.Instance.Find(activeLine);
                if (_completion.Items.Count == 1 &&
                    _completion.Items[0].Insert.Trim().Equals(activeLine[_completion.Start..].Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    _completion = CommandCompletionResult.Empty;
                }
                _selectedSuggestion = 0;
            }

            if (_dismissedAutocomplete || _completion.Items.Count == 0)
            {
                return;
            }

            if (commandFocused)
            {
                if (ImGui.IsKeyPressed(ImGuiKey.Escape, false))
                {
                    _dismissedAutocomplete = true;
                    return;
                }

                if (ImGui.IsKeyPressed(ImGuiKey.DownArrow, true))
                {
                    _selectedSuggestion = (_selectedSuggestion + 1) % _completion.Items.Count;
                }
                else if (ImGui.IsKeyPressed(ImGuiKey.UpArrow, true))
                {
                    _selectedSuggestion = (_selectedSuggestion - 1 + _completion.Items.Count) % _completion.Items.Count;
                }
                else if (ImGui.IsKeyPressed(ImGuiKey.Tab, false) || ImGui.IsKeyPressed(ImGuiKey.Enter, false))
                {
                    AcceptSuggestion(_selectedSuggestion);
                    return;
                }
            }

            float rowHeight = ImGui.GetTextLineHeightWithSpacing() + 4f * _scale;
            int visibleRows = Math.Min(6, _completion.Items.Count);
            float boxHeight = visibleRows * rowHeight + 8f * _scale;

            if (ImGui.BeginChild("##CommandAutocomplete", new Vector2(284 * _scale, boxHeight), true))
            {
                ImDrawListPtr dl = ImGui.GetWindowDrawList();
                float availW = ImGui.GetContentRegionAvail().X;

                for (int i = 0; i < _completion.Items.Count; i++)
                {
                    CommandSuggestion s = _completion.Items[i];
                    Vector2 rowPos = ImGui.GetCursorScreenPos();
                    ImGui.Dummy(new Vector2(availW, rowHeight));
                    if (!ImGui.IsItemVisible()) continue;

                    bool hovered = ImGui.IsMouseHoveringRect(rowPos, rowPos + new Vector2(availW, rowHeight)) && ImGui.IsWindowHovered();
                    bool isSelected = i == _selectedSuggestion;

                    if (isSelected || hovered)
                    {
                        uint bgCol = hovered ? 0x55FFFFFFu : 0x33FFFFFFu;
                        dl.AddRectFilled(rowPos, rowPos + new Vector2(availW, rowHeight), bgCol, 4f * _scale);
                    }

                    if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                    {
                        AcceptSuggestion(i);
                        break;
                    }

                    float x = rowPos.X + 4f * _scale;
                    float textY = rowPos.Y + (rowHeight - ImGui.GetTextLineHeight()) * 0.5f;

                    if (s.Icon > 0)
                    {
                        ISharedImmediateTexture? tex = TexturesHelper.GetTextureFromIconId(s.Icon);
                        if (tex != null)
                        {
                            float iconSize = ImGui.GetTextLineHeight();
                            float iconY = rowPos.Y + (rowHeight - iconSize) * 0.5f;
                            dl.AddImage(tex.GetWrapOrEmpty().Handle, new Vector2(x, iconY), new Vector2(x + iconSize, iconY + iconSize));
                            x += iconSize + 4f * _scale;
                        }
                    }

                    string kindTag = s.Kind switch
                    {
                        CommandSuggestKind.Emote => "emote",
                        CommandSuggestKind.Option => "option",
                        CommandSuggestKind.Placeholder => "arg",
                        _ => "cmd",
                    };
                    float tagW = ImGui.CalcTextSize(kindTag).X;
                    uint tagCol = s.Kind switch
                    {
                        CommandSuggestKind.Emote => 0xFF99CCFFu,
                        CommandSuggestKind.Option => 0xFF99FFAAu,
                        CommandSuggestKind.Placeholder => 0xFFFFCC88u,
                        _ => 0xFFBBBBBBu,
                    };

                    dl.AddText(new Vector2(x, textY), 0xFFFFFFFFu, s.Label);
                    float usedW = ImGui.CalcTextSize(s.Label).X + 8f * _scale;

                    if (!string.IsNullOrEmpty(s.Detail) && (x + usedW + 30f * _scale) < (rowPos.X + availW - tagW - 8f * _scale))
                    {
                        dl.AddText(new Vector2(x + usedW, textY), 0xFF999999u, s.Detail);
                    }

                    dl.AddText(new Vector2(rowPos.X + availW - tagW - 4f * _scale, textY), tagCol, kindTag);
                }
            }
            ImGui.EndChild();
        }

        private void AcceptSuggestion(int index)
        {
            if (CommandElement == null || index < 0 || index >= _completion.Items.Count) return;

            CommandSuggestion s = _completion.Items[index];
            int lineStart = _commandInputText.LastIndexOf('\n') + 1;
            int start = Math.Clamp(lineStart + _completion.Start, lineStart, _commandInputText.Length);
            _commandInputText = _commandInputText[..start] + s.Insert;
            CommandElement.Command = _commandInputText;

            // Helpful default: if Name is still "New Command" or empty, fill from the picked command
            if (string.IsNullOrWhiteSpace(_inputText) || _inputText == "New Command")
            {
                string autoName = !string.IsNullOrWhiteSpace(s.Detail) && s.Kind == CommandSuggestKind.Emote
                    ? s.Detail
                    : s.Label.TrimStart('/');
                if (autoName.Length > 0)
                {
                    _inputText = char.ToUpperInvariant(autoName[0]) + autoName[1..];
                    CommandElement.Name = _inputText;
                }
            }

            // If picking an emote with an icon and IconID is still default, adopt its icon
            if (s.Icon > 0 && CommandElement.IconID == 66001)
            {
                CommandElement.IconID = s.Icon;
                _iconInputText = $"{s.Icon}";
            }

            _lastCompletedFor = "\0";
            _refocusCommandInput = true;
        }
    }
}
