using Dalamud.Interface;
using Dalamud.Interface.Internal;
using DelvUI.Helpers;
using FFXIVClientStructs.FFXIV.Client.Game;
using Dalamud.Bindings.ImGui;
using System;
using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using CherryPie.Models.Elements;

namespace CherryPie.Helpers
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

        public static uint ColorToU32(float r, float g, float b, float a)
        {
            uint cr = (uint)(Math.Clamp(r, 0f, 1f) * 255f + 0.5f);
            uint cg = (uint)(Math.Clamp(g, 0f, 1f) * 255f + 0.5f);
            uint cb = (uint)(Math.Clamp(b, 0f, 1f) * 255f + 0.5f);
            uint ca = (uint)(Math.Clamp(a, 0f, 1f) * 255f + 0.5f);
            return (ca << 24) | (cb << 16) | (cg << 8) | cr;
        }

        public static uint ColorToU32(in Vector4 v) => ColorToU32(v.X, v.Y, v.Z, v.W);

        public static void DrawIcon(uint iconId, bool hq, Vector2 position, Vector2 size, float alpha, ImDrawListPtr drawList)
        {
            ISharedImmediateTexture? texture = TexturesHelper.GetTextureFromIconId(iconId, hq);
            if (texture == null) return;

            uint color = ColorToU32(1f, 1f, 1f, alpha);
            drawList.AddImage(texture.GetWrapOrEmpty().Handle, position, position + size, Vector2.Zero, Vector2.One, color);
        }

        public static void DrawElementIcon(RingElement element, Vector2 position, Vector2 size, float alpha, ImDrawListPtr drawList)
        {
            switch (element.IconType)
            {
                case IconSource.Dalamud:
                    if (element.FontAwesomeIconId > 0)
                    {
                        DrawFontAwesomeIcon((FontAwesomeIcon)element.FontAwesomeIconId, position, size, element.IconColor, alpha, drawList);
                        return;
                    }
                    break;

                case IconSource.Custom:
                    {
                        ISharedImmediateTexture? tex = CustomIconsHelper.GetCustomIconTexture(element.CustomIconPath);
                        if (tex != null)
                        {
                            uint color = ColorToU32(1f, 1f, 1f, alpha);
                            drawList.AddImage(tex.GetWrapOrEmpty().Handle, position, position + size, Vector2.Zero, Vector2.One, color);
                            return;
                        }
                        break;
                    }

                case IconSource.Plugin:
                    {
                        ISharedImmediateTexture? tex = CustomIconsHelper.GetPluginIconTexture(element.CustomIconPath);
                        if (tex != null)
                        {
                            uint color = ColorToU32(1f, 1f, 1f, alpha);
                            drawList.AddImage(tex.GetWrapOrEmpty().Handle, position, position + size, Vector2.Zero, Vector2.One, color);
                            return;
                        }
                        break;
                    }
            }

            if (element.IconID > 0)
            {
                DrawIcon(element.IconID, element.isHQ(), position, size, alpha, drawList);
            }
        }

        public static void DrawElementIconInLayout(RingElement element, Vector2 size)
        {
            Vector2 pos = ImGui.GetCursorScreenPos();
            ImGui.Dummy(size);
            DrawElementIcon(element, pos, size, 1f, ImGui.GetWindowDrawList());
        }

        public static unsafe void DrawFontAwesomeIcon(FontAwesomeIcon icon, Vector2 position, Vector2 size, Vector4 tint, float alpha, ImDrawListPtr drawList)
        {
            if (alpha <= 0.01f) return;

            string glyph = icon.ToIconString();
            if (string.IsNullOrEmpty(glyph)) return;

            float targetSize = MathF.Min(size.X, size.Y) * 0.72f;
            if (targetSize < 8f) targetSize = 8f;

            using var lockedFont = FontsHelper.LockIconFont();
            ImFontPtr font = UiBuilder.IconFont;
            if (lockedFont != null && !lockedFont.ImFont.IsNull && lockedFont.ImFont.FindGlyphNoFallback((ushort)icon) != null)
            {
                font = lockedFont.ImFont;
            }

            float baseFontSize = font.FontSize > 0f ? font.FontSize : 16f;
            float scaleRatio = targetSize / baseFontSize;

            ImGui.PushFont(font);
            Vector2 baseGlyphSize = ImGui.CalcTextSize(glyph);
            ImGui.PopFont();

            Vector2 glyphSize = baseGlyphSize * scaleRatio;
            Vector2 glyphPos = position + (size - glyphSize) * 0.5f;

            uint outlineCol = ColorToU32(0f, 0f, 0f, 0.85f * alpha);
            uint fillCol = ColorToU32(tint.X, tint.Y, tint.Z, tint.W * alpha);

            float d = MathF.Max(1f, targetSize * 0.03f);
            drawList.AddText(font, targetSize, new Vector2(glyphPos.X - d, glyphPos.Y - d), outlineCol, glyph);
            drawList.AddText(font, targetSize, new Vector2(glyphPos.X + d, glyphPos.Y - d), outlineCol, glyph);
            drawList.AddText(font, targetSize, new Vector2(glyphPos.X - d, glyphPos.Y + d), outlineCol, glyph);
            drawList.AddText(font, targetSize, new Vector2(glyphPos.X + d, glyphPos.Y + d), outlineCol, glyph);
            drawList.AddText(font, targetSize, glyphPos, fillCol, glyph);
        }

        public static void DrawOutlinedText(string text, Vector2 pos, bool centered, float scale, ImDrawListPtr drawList, int? thicknessOverride = null, float alpha = 1f)
        {
            if (alpha <= 0.01f) return;
            Vector4 tc = Plugin.Settings.TextColor;
            Vector4 oc = Plugin.Settings.TextOutlineColor;
            uint textColor = ColorToU32(tc.X, tc.Y, tc.Z, tc.W * alpha);
            uint outlineColor = ColorToU32(oc.X, oc.Y, oc.Z, oc.W * alpha);
            int thickness = thicknessOverride ?? Math.Clamp(Plugin.Settings.TextOutlineThickness, 0, 3);
            DrawOutlinedText(text, pos, centered, scale, textColor, outlineColor, drawList, thickness);
        }
        public static void DrawOutlinedText(string text, Vector2 pos, bool centered, float scale, uint color, uint outlineColor, ImDrawListPtr drawList, int thickness = 1)
        {
            if (string.IsNullOrEmpty(text)) return;

            FontsHelper.PushFont(scale);

            try
            {
                if (centered && text.IndexOf('\n') >= 0)
                {
                    string[] lines = text.Split('\n');
                    float lineHeight = ImGui.GetTextLineHeight();
                    float totalHeight = lines.Length * lineHeight;
                    float startY = pos.Y - totalHeight * 0.5f;

                    for (int li = 0; li < lines.Length; li++)
                    {
                        string line = lines[li].TrimEnd('\r');
                        if (line.Length == 0) continue;
                        Vector2 lineSize = ImGui.CalcTextSize(line);
                        Vector2 linePos = new Vector2(pos.X - lineSize.X * 0.5f, startY + li * lineHeight);
                        DrawSingleLineOutlined(line, linePos, color, outlineColor, drawList, thickness);
                    }
                }
                else
                {
                    if (centered)
                    {
                        Vector2 size = ImGui.CalcTextSize(text);
                        pos -= size * 0.5f;
                    }

                    DrawSingleLineOutlined(text, pos, color, outlineColor, drawList, thickness);
                }
            }
            finally
            {
                FontsHelper.PopFont();
            }
        }

        private static void DrawSingleLineOutlined(string text, Vector2 pos, uint color, uint outlineColor, ImDrawListPtr drawList, int thickness)
        {
            if (thickness == 1)
            {
                // 4-diagonal outline: 45% fewer text draw calls & vertices than 8-way while staying crisp
                drawList.AddText(new Vector2(pos.X - 1f, pos.Y - 1f), outlineColor, text);
                drawList.AddText(new Vector2(pos.X + 1f, pos.Y - 1f), outlineColor, text);
                drawList.AddText(new Vector2(pos.X - 1f, pos.Y + 1f), outlineColor, text);
                drawList.AddText(new Vector2(pos.X + 1f, pos.Y + 1f), outlineColor, text);
            }
            else if (thickness > 1)
            {
                for (int i = 1; i <= thickness; i++)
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
            }

            drawList.AddText(pos, color, text);
        }

        public static void DrawCooldown(ActionType type, uint id, Vector2 position, Vector2 size, float scale, ImDrawListPtr drawList, float alpha = 1f)
        {
            DrawCooldown(type, CooldownHelper.GetCooldownInfo(type, id), position, size, scale, drawList, alpha);
        }

        public static void DrawCooldown(ActionType type, in CooldownInfo info, Vector2 position, Vector2 size, float scale, ImDrawListPtr drawList, float alpha = 1f)
        {
            if (!info.IsOnCooldown || alpha <= 0.01f) return;

            float completion = 1f - (info.Elapsed / info.Total);
            float endAngle = (float)Math.PI * 2f * -completion;
            float offset = (float)Math.PI / 2f;

            float baseAlpha = (type == ActionType.Action && info.MaxCharges > 1 && info.Charges > 0) ? 0.4f : 0.8f;
            uint color = ColorToU32(0f, 0f, 0f, baseAlpha * alpha);

            ImGui.PushClipRect(position - size / 2f, position + size / 2f, false);
            drawList.PathArcTo(position, size.X / 2f, endAngle - offset, -offset, 32);
            drawList.PathStroke(color, ImDrawFlags.None, size.X);
            ImGui.PopClipRect();

            int remaining = (int)Math.Truncate(info.Total - info.Elapsed);
            DrawOutlinedText(GetCachedIntString(remaining), position, true, scale, drawList, null, alpha);
        }

        public static void PushAccentColors()
        {
            Vector4 accent = ImGui.GetStyle().Colors[(int)ImGuiCol.TabActive];
            if (accent.W < 0.2f)
            {
                accent = ImGui.GetStyle().Colors[(int)ImGuiCol.TitleBgActive];
            }
            accent.W = 1f;
            Vector4 accentBright = new Vector4(
                MathF.Min(1f, accent.X * 1.15f + 0.05f),
                MathF.Min(1f, accent.Y * 1.15f + 0.05f),
                MathF.Min(1f, accent.Z * 1.15f + 0.05f),
                1f
            );

            ImGui.PushStyleColor(ImGuiCol.CheckMark, accentBright);
            ImGui.PushStyleColor(ImGuiCol.SliderGrab, accent);
            ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, accentBright);
        }

        public static void PopAccentColors()
        {
            ImGui.PopStyleColor(3);
        }

        public static void PushTableStyle()
        {
            ImGui.PushStyleColor(ImGuiCol.TableHeaderBg, new Vector4(0.08f, 0.07f, 0.12f, 0.92f));
            ImGui.PushStyleColor(ImGuiCol.TableRowBg, new Vector4(0.05f, 0.045f, 0.075f, 0.78f));
            ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt, new Vector4(0.075f, 0.065f, 0.11f, 0.82f));
            ImGui.PushStyleColor(ImGuiCol.TableBorderLight, new Vector4(1f, 1f, 1f, 0.05f));
            ImGui.PushStyleColor(ImGuiCol.TableBorderStrong, new Vector4(1f, 1f, 1f, 0.10f));
            ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(6f * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale, 5f * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale));
        }

        public static void PopTableStyle()
        {
            ImGui.PopStyleVar();
            ImGui.PopStyleColor(5);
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
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.76f, 0.73f, 0.84f, 1f));
                ImGui.TextUnformatted(title);
                ImGui.PopStyleColor();
            }

            float pad = 10f * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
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

            float rounding = 8f * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
            uint bgCol = ImGui.ColorConvertFloat4ToU32(new Vector4(0.055f, 0.048f, 0.082f, 0.72f));
            uint borderCol = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.08f));

            dl.AddRectFilled(_sectionMin, boxMax, bgCol, rounding);
            dl.AddRect(_sectionMin, boxMax, borderCol, rounding);
            dl.ChannelsMerge();

            ImGui.SetCursorScreenPos(new Vector2(_sectionMin.X, boxMax.Y + 8f * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale));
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
