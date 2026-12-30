using Dalamud.Interface.Internal;
using DelvUI.Helpers;
using FFXIVClientStructs.FFXIV.Client.Game;
using Dalamud.Bindings.ImGui;
using System;
using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;

namespace TPie.Helpers
{
    internal static class DrawHelper
    {
        private static readonly string[] _intStrings = BuildIntStrings(1000);

        private static string[] BuildIntStrings(int count)
        {
            string[] arr = new string[count];
            for (int i = 0; i < count; i++)
            {
                arr[i] = i.ToString();
            }
            return arr;
        }

        public static string GetCachedIntString(int value)
        {
            return (uint)value < (uint)_intStrings.Length ? _intStrings[value] : value.ToString();
        }

        public static void DrawIcon(uint iconId, bool hq, Vector2 position, Vector2 size, float alpha, ImDrawListPtr drawList)
        {
            ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(iconId, hq);
            if (texture == null) return;

            uint color = ImGui.ColorConvertFloat4ToU32(new Vector4(1, 1, 1, alpha));
            drawList.AddImage(texture.GetWrapOrEmpty().Handle, position, position + size, Vector2.Zero, Vector2.One, color);
        }

        public static void DrawOutlinedText(string text, Vector2 pos, bool centered, float scale, ImDrawListPtr drawList, int? thicknessOverride = null)
        {
            uint textColor = ImGui.ColorConvertFloat4ToU32(Plugin.Settings.TextColor);
            uint outlineColor = ImGui.ColorConvertFloat4ToU32(Plugin.Settings.TextOutlineColor);
            int thickness = thicknessOverride ?? Math.Clamp(Plugin.Settings.TextOutlineThickness, 0, 3);
            DrawOutlinedText(text, pos, centered, scale, textColor, outlineColor, drawList, thickness);
        }
        public static void DrawOutlinedText(string text, Vector2 pos, bool centered, float scale, uint color, uint outlineColor, ImDrawListPtr drawList, int thickness = 1)
        {
            FontsHelper.PushFont(scale);

            try
            {
                if (centered)
                {
                    Vector2 size = ImGui.CalcTextSize(text);
                    pos = pos - size / 2f;
                }

                // outline
                for (int i = 1; i < thickness + 1; i++)
                {
                    drawList.AddText(new Vector2(pos.X - i, pos.Y + i), outlineColor, text);
                    drawList.AddText(new Vector2(pos.X, pos.Y + i), outlineColor, text);
                    drawList.AddText(new Vector2(pos.X + i, pos.Y + i), outlineColor, text);
                    drawList.AddText(new Vector2(pos.X - i, pos.Y), outlineColor, text);
                    drawList.AddText(new Vector2(pos.X + i, pos.Y), outlineColor, text);
                    drawList.AddText(new Vector2(pos.X - i, pos.Y - i), outlineColor, text);
                    drawList.AddText(new Vector2(pos.X, pos.Y - i), outlineColor, text);
                    drawList.AddText(new Vector2(pos.X + i, pos.Y - i), outlineColor, text);
                }

                // text
                drawList.AddText(new Vector2(pos.X, pos.Y), color, text);
            } 
            finally 
            {
                FontsHelper.PopFont();
            }
        }

        public static void DrawCooldown(ActionType type, uint id, Vector2 position, Vector2 size, float scale, ImDrawListPtr drawList)
        {
            DrawCooldown(type, CooldownHelper.GetCooldownInfo(type, id), position, size, scale, drawList);
        }

        public static void DrawCooldown(ActionType type, in CooldownInfo info, Vector2 position, Vector2 size, float scale, ImDrawListPtr drawList)
        {
            if (!info.IsOnCooldown) return;

            float completion = 1f - (info.Elapsed / info.Total);
            float endAngle = (float)Math.PI * 2f * -completion;
            float offset = (float)Math.PI / 2f;

            uint color = (type == ActionType.Action && info.MaxCharges > 1 && info.Charges > 0)
                ? 0x66000000u
                : 0xCC000000u;

            ImGui.PushClipRect(position - size / 2f, position + size / 2f, false);
            drawList.PathArcTo(position, size.X / 2f, endAngle - offset, -offset, 32);
            drawList.PathStroke(color, ImDrawFlags.None, size.X);
            ImGui.PopClipRect();

            int remaining = (int)Math.Truncate(info.Total - info.Elapsed);
            DrawOutlinedText(GetCachedIntString(remaining), position, true, scale, drawList);
        }

        public static void SetTooltip(string message)
        {
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(message);
            }
        }

        private static Vector2 _sectionMin;
        private static float _sectionPad;

        /// <summary>
        /// Draws an auto-sizing bordered card section with zero scrollbars.
        /// </summary>
        public static void BeginSection(string? title = null)
        {
            if (!string.IsNullOrEmpty(title))
            {
                ImGui.TextUnformatted(title);
            }

            float pad = 8f * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
            _sectionPad = pad;
            _sectionMin = ImGui.GetCursorScreenPos();

            ImDrawListPtr dl = ImGui.GetWindowDrawList();
            dl.ChannelsSplit(2);
            dl.ChannelsSetCurrent(1);

            ImGui.SetCursorScreenPos(_sectionMin + new Vector2(pad, pad));
            ImGui.BeginGroup();
        }

        public static void EndSection()
        {
            ImGui.EndGroup();

            float pad = _sectionPad;
            Vector2 contentMax = ImGui.GetItemRectMax();
            float rightEdge = _sectionMin.X + ImGui.GetContentRegionAvail().X;
            Vector2 boxMax = new Vector2(MathF.Max(rightEdge, contentMax.X + pad), contentMax.Y + pad);

            ImDrawListPtr dl = ImGui.GetWindowDrawList();
            dl.ChannelsSetCurrent(0);

            float rounding = ImGui.GetStyle().ChildRounding;
            if (rounding < 2f) rounding = 4f;
            uint bgCol = ImGui.GetColorU32(ImGuiCol.ChildBg);
            uint borderCol = ImGui.GetColorU32(ImGuiCol.Border);

            if ((bgCol & 0xFF000000u) != 0)
            {
                dl.AddRectFilled(_sectionMin, boxMax, bgCol, rounding);
            }
            dl.AddRect(_sectionMin, boxMax, borderCol, rounding);
            dl.ChannelsMerge();

            ImGui.SetCursorScreenPos(new Vector2(_sectionMin.X, boxMax.Y + ImGui.GetStyle().ItemSpacing.Y));
        }

        public static (bool, bool) DrawConfirmationModal(string title, params string[] textLines)
        {
            bool didConfirm = false;
            bool didClose = false;

            ImGui.OpenPopup(title);

            Vector2 center = ImGui.GetMainViewport().GetCenter();
            ImGui.SetNextWindowPos(center, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));

            bool p_open = true; // i've no idea what this is used for

            if (ImGui.BeginPopupModal(title, ref p_open, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
            {
                float width = 300;
                float height = Math.Min((ImGui.CalcTextSize(" ").Y + 5) * textLines.Length, 240);

                ImGui.BeginChild("confirmation_modal_message", new Vector2(width, height), false);
                foreach (string text in textLines)
                {
                    ImGui.Text(text);
                }
                ImGui.EndChild();

                ImGui.NewLine();

                if (ImGui.Button("OK", new Vector2(width / 2f - 5, 24)))
                {
                    ImGui.CloseCurrentPopup();
                    didConfirm = true;
                    didClose = true;
                }

                ImGui.SetItemDefaultFocus();
                ImGui.SameLine();
                if (ImGui.Button("Cancel", new Vector2(width / 2f - 5, 24)))
                {
                    ImGui.CloseCurrentPopup();
                    didClose = true;
                }

                ImGui.EndPopup();
            }
            // close button on nav
            else
            {
                didClose = true;
            }

            return (didConfirm, didClose);
        }
    }
}
