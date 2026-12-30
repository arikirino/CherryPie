using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Logging;
using Dalamud.Bindings.ImGui;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using TPie.Helpers;
using TPie.Models;
using TPie.Models.Elements;

namespace TPie.Config
{
    internal class SettingsWindow : Window
    {
        private Settings Settings => Plugin.Settings;
        private List<Ring> Rings => Settings.Rings;

        private string[] _fontSizes;
        private string[] _fontSourceNames;
        private string[] _animationNames;
        private string[] _easingNames;

        private string _systemFontSearch = "";

        private Vector2 _windowPos = Vector2.Zero;
        private Vector2 RingWindowPos => _windowPos + new Vector2(410 * _scale, 0);

        private Ring? _removingRing = null;
        private bool _applyingGlobalBorderSettings = false;
        private bool _openImportTPieModal = false;
        private string _tpieSettingsPath = "";
        private string _tpieImportStatus = "";
        private bool _tpieImportOk = false;

        private float _scale => ImGuiHelpers.GlobalScale;

        public SettingsWindow(string name) : base(name)
        {
            Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollWithMouse;
            Size = new Vector2(420, 540);

            _fontSizes = new string[40 - 9];
            for (int i = 10; i <= 40; i++)
            {
                _fontSizes[i - 10] = $"{i}";
            }

            _fontSourceNames = new string[]
            {
                "Expressway (Bundled)", "Dalamud Default", "Windows Font", "Custom File"
            };

            _animationNames = new string[]
            {
                "None", "Spiral", "Sequential", "Fade", "Pop", "Bloom"
            };

            _easingNames = new string[]
            {
                "Cubic Out", "Quint Out", "Expo Out", "Back Out", "Elastic Out", "Linear"
            };
        }

        public override void OnClose()
        {
            Settings.Save(Settings);
        }

        public override void Draw()
        {
            _windowPos = ImGui.GetWindowPos();

            if (!ImGui.BeginTabBar("##TPie_Settings_TabBar"))
            {
                return;
            }

            // General
            if (ImGui.BeginTabItem("General ##TPie_Settings"))
            {
                DrawGeneralTab();
                ImGui.EndTabItem();
            }

            // Appearance (Font & Grid Background)
            if (ImGui.BeginTabItem("Appearance ##TPie_Settings"))
            {
                DrawAppearanceTab();
                ImGui.EndTabItem();
            }

            // Global Border Settings
            if (ImGui.BeginTabItem("Borders ##TPie_Settings"))
            {
                DrawGlobalBorderSettingsTab();
                ImGui.EndTabItem();
            }

            // Rings
            if (ImGui.BeginTabItem("Rings ##TPie_Settings"))
            {
                DrawRingsTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        public static void OpenUrl(string url)
        {
            try
            {
                Process.Start(url);
            }
            catch
            {
                try
                {
                    // hack because of this: https://github.com/dotnet/corefx/issues/10361
                    if (RuntimeInformation.IsOSPlatform(osPlatform: OSPlatform.Windows))
                    {
                        url = url.Replace("&", "^&");
                        Process.Start(new ProcessStartInfo("cmd", $"/c start {url}") { CreateNoWindow = true });
                    }
                    else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                    {
                        Process.Start("xdg-open", url);
                    }
                }
                catch (Exception e)
                {
                    Plugin.Logger.Error("Error trying to open url: " + e.Message);
                }
            }
        }

        private void DrawGeneralTab()
        {
            // position
            ImGui.Text("Position");
            ImGui.BeginChild("##Position", new Vector2(404 * _scale, 70 * _scale), true);
            {
                if (ImGui.RadioButton("At Cursor", Settings.AppearAtCursor))
                {
                    Settings.AppearAtCursor = true;
                }

                if (Settings.AppearAtCursor)
                {
                    ImGui.SameLine(0, 16 * _scale);
                    ImGui.Checkbox("Center Grid on Cursor", ref Settings.GridCenterAtCursor);
                    DrawHelper.SetTooltip("When enabled, Grid menus open centered on the cursor instead of beside it.");
                }

                if (ImGui.RadioButton("Set Position", !Settings.AppearAtCursor))
                {
                    Settings.AppearAtCursor = false;
                }
                DrawHelper.SetTooltip("(0,0) is the center of the screen");

                if (!Settings.AppearAtCursor)
                {
                    ImGui.SameLine();
                    ImGui.PushItemWidth(140 * _scale);
                    ImGui.DragFloat2("##Position", ref Settings.CenterPositionOffset, 0.5f, -4000, 4000);
                    ImGui.PopItemWidth();
                    DrawHelper.SetTooltip("(0,0) is the center of the screen");

                    ImGui.SameLine();
                    ImGui.Checkbox("Center Cursor", ref Settings.AutoCenterCursor);
                    DrawHelper.SetTooltip("Your cursor will automatically move to the center of the ring when activated.");
                }
            }
            ImGui.EndChild();

            // keybinds
            ImGui.Spacing();
            ImGui.Text("Keybinds");
            ImGui.BeginChild("##Keybinds", new Vector2(404 * _scale, 64 * _scale), true);
            {
                ImGui.Checkbox("Keybind Passthrough", ref Settings.KeybindPassthrough);
                DrawHelper.SetTooltip("When enabled, Cherry Pie won't prevent the game from receiving a key press assigned for a ring.");

                ImGui.SameLine();
                ImGui.Checkbox("Enable Quick Settings", ref Settings.EnableQuickSettings);
                DrawHelper.SetTooltip("When enabled, double right-clicking when a ring is opened will open the settings for that ring.");

                ImGui.Checkbox("Enable Escape key to close rings", ref Settings.EnableEscapeKeybind);
                DrawHelper.SetTooltip("When enabled, pressing the Escape key while a ring with a toggleable keybind is opened will immediately close it.");
            }
            ImGui.EndChild();

            // style
            ImGui.Spacing();
            ImGui.Text("Display");
            ImGui.BeginChild("##Style", new Vector2(404 * _scale, 64 * _scale), true);
            {
                ImGui.Checkbox("Draw Radial Background", ref Settings.DrawRingBackground);

                ImGui.SameLine();
                ImGui.Checkbox("Resize Icons When Hovered", ref Settings.AnimateIconSizes);

                ImGui.Checkbox("Show Cooldowns", ref Settings.ShowCooldowns);

                ImGui.SameLine();
                ImGui.Checkbox("Show Remaining Item Count", ref Settings.ShowRemainingItemCount);
            }
            ImGui.EndChild();

            // animation
            ImGui.Spacing();
            ImGui.Text("Animation");
            ImGui.BeginChild("##Animation", new Vector2(404 * _scale, 68 * _scale), true);
            {
                ImGui.PushItemWidth(115 * _scale);
                int animIndex = (int)Settings.AnimationType;
                if (ImGui.Combo("Style##AnimationType", ref animIndex, _animationNames, _animationNames.Length))
                {
                    Settings.AnimationType = (RingAnimationType)animIndex;
                }
                ImGui.PopItemWidth();

                ImGui.SameLine();
                ImGui.PushItemWidth(115 * _scale);
                int easingIndex = (int)Settings.AnimationEasing;
                if (ImGui.Combo("Easing##AnimationEasing", ref easingIndex, _easingNames, _easingNames.Length))
                {
                    Settings.AnimationEasing = (RingEasingType)easingIndex;
                }
                ImGui.PopItemWidth();

                ImGui.PushItemWidth(115 * _scale);
                ImGui.DragFloat("Duration", ref Settings.AnimationDuration, 0.01f, 0f, 1.5f, "%.2fs");
                ImGui.PopItemWidth();
                DrawHelper.SetTooltip("Animation duration in seconds");

                ImGui.SameLine();
                ImGui.PushItemWidth(115 * _scale);
                ImGui.DragFloat("Hover Scale", ref Settings.HoverScale, 0.02f, 1f, 2f, "%.2fx");
                ImGui.PopItemWidth();
                DrawHelper.SetTooltip("Scale multiplier for the hovered icon");
            }
            ImGui.EndChild();
        }

        private void DrawAppearanceTab()
        {
            ImGui.BeginChild("##AppearanceScroll", new Vector2(404 * _scale, 468 * _scale), false);
            {
                // Font section
                ImGui.Text("Font & Labels");
                ImGui.BeginChild("##FontSection", new Vector2(396 * _scale, 178 * _scale), true);
                {
                    ImGui.PushItemWidth(180 * _scale);
                    int srcIndex = (int)Settings.FontSource;
                    if (ImGui.Combo("Font Source", ref srcIndex, _fontSourceNames, _fontSourceNames.Length))
                    {
                        Settings.FontSource = (FontSourceMode)srcIndex;
                        Settings.UseCustomFont = Settings.FontSource != FontSourceMode.Dalamud;
                        FontsHelper.LoadFont();
                    }
                    ImGui.PopItemWidth();

                    if (Settings.FontSource == FontSourceMode.SystemFont)
                    {
                        var fonts = FontsHelper.GetSystemFonts();
                        string preview = string.IsNullOrEmpty(Settings.SystemFontFile)
                            ? "Select Windows font..."
                            : Path.GetFileNameWithoutExtension(Settings.SystemFontFile);

                        ImGui.PushItemWidth(240 * _scale);
                        if (ImGui.BeginCombo("Font##WinFont", preview))
                        {
                            ImGui.PushItemWidth(-1);
                            ImGui.InputTextWithHint("##FontFilter", "Search fonts...", ref _systemFontSearch, 64);
                            ImGui.PopItemWidth();
                            ImGui.Separator();

                            for (int i = 0; i < fonts.Count; i++)
                            {
                                var f = fonts[i];
                                if (!string.IsNullOrEmpty(_systemFontSearch) &&
                                    !f.Label.Contains(_systemFontSearch, StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }

                                bool selected = string.Equals(Settings.SystemFontFile, f.FileName, StringComparison.OrdinalIgnoreCase);
                                if (ImGui.Selectable(f.Label, selected))
                                {
                                    Settings.SystemFontFile = f.FileName;
                                    Settings.UseCustomFont = true;
                                    FontsHelper.LoadFont();
                                }
                                if (selected) ImGui.SetItemDefaultFocus();
                            }

                            ImGui.EndCombo();
                        }
                        ImGui.PopItemWidth();
                    }
                    else if (Settings.FontSource == FontSourceMode.CustomFile)
                    {
                        ImGui.PushItemWidth(240 * _scale);
                        ImGui.InputTextWithHint("##CustomFontPath", @"C:\path\to\font.ttf", ref Settings.CustomFontPath, 512);
                        ImGui.PopItemWidth();
                        ImGui.SameLine();
                        if (ImGui.Button("Load##FontLoad"))
                        {
                            Settings.UseCustomFont = true;
                            FontsHelper.LoadFont();
                        }
                    }

                    if (Settings.FontSource != FontSourceMode.Dalamud)
                    {
                        ImGui.PushItemWidth(100 * _scale);
                        int fontIndex = Math.Clamp(Settings.FontSize - 10, 0, _fontSizes.Length - 1);
                        if (ImGui.Combo("Size##FontSize", ref fontIndex, _fontSizes, _fontSizes.Length))
                        {
                            Settings.FontSize = fontIndex + 10;
                            FontsHelper.LoadFont();
                        }
                        ImGui.PopItemWidth();

                        ImGui.SameLine();
                        ImGui.PushItemWidth(85 * _scale);
                        ImGui.DragInt("Outline##OutlineThick", ref Settings.TextOutlineThickness, 0.05f, 0, 3);
                        ImGui.PopItemWidth();
                        DrawHelper.SetTooltip("Outline thickness in pixels (0 = no outline)");
                    }
                    else
                    {
                        ImGui.PushItemWidth(100 * _scale);
                        ImGui.DragInt("Outline##OutlineThick", ref Settings.TextOutlineThickness, 0.05f, 0, 3);
                        ImGui.PopItemWidth();
                    }

                    ImGui.ColorEdit4("Text Color", ref Settings.TextColor, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaBar);
                    ImGui.SameLine(0, 16 * _scale);
                    ImGui.ColorEdit4("Outline Color", ref Settings.TextOutlineColor, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaBar);
                }
                ImGui.EndChild();

                // Grid Menu Background section
                ImGui.Spacing();
                ImGui.Text("Grid (Dropdown) Background");
                ImGui.BeginChild("##GridBgSection", new Vector2(396 * _scale, 232 * _scale), true);
                {
                    ImGui.ColorEdit4("Background Color", ref Settings.GridBgColor, ImGuiColorEditFlags.AlphaBar | ImGuiColorEditFlags.AlphaPreviewHalf);

                    ImGui.Checkbox("Tint border with ring color", ref Settings.GridUseRingColorForBorder);
                    if (Settings.GridUseRingColorForBorder)
                    {
                        ImGui.PushItemWidth(140 * _scale);
                        float borderAlpha = Settings.GridBorderColor.W;
                        if (ImGui.SliderFloat("Border Opacity", ref borderAlpha, 0f, 1f, "%.2f"))
                        {
                            Settings.GridBorderColor.W = borderAlpha;
                        }
                        ImGui.PopItemWidth();
                    }
                    else
                    {
                        ImGui.ColorEdit4("Border Color", ref Settings.GridBorderColor, ImGuiColorEditFlags.AlphaBar | ImGuiColorEditFlags.AlphaPreviewHalf);
                    }

                    ImGui.PushItemWidth(105 * _scale);
                    ImGui.DragFloat("Border Width", ref Settings.GridBorderThickness, 0.1f, 0f, 6f, "%.2fpx");
                    ImGui.PopItemWidth();

                    ImGui.SameLine();
                    ImGui.PushItemWidth(105 * _scale);
                    ImGui.DragFloat("Rounding", ref Settings.GridCornerRadius, 0.5f, 0f, 32f, "%.0fpx");
                    ImGui.PopItemWidth();

                    ImGui.PushItemWidth(105 * _scale);
                    ImGui.DragFloat("Padding", ref Settings.GridOuterPadding, 0.5f, 0f, 32f, "%.0fpx");
                    ImGui.PopItemWidth();

                    ImGui.SameLine();
                    ImGui.Checkbox("Drop Shadow", ref Settings.GridDrawShadow);

                    ImGui.Separator();
                    ImGui.TextUnformatted("Background Image (optional PNG/JPG)");
                    ImGui.PushItemWidth(250 * _scale);
                    ImGui.InputTextWithHint("##GridBgImg", @"C:\path\to\background.png", ref Settings.GridBackgroundImagePath, 512);
                    ImGui.PopItemWidth();
                    ImGui.SameLine();
                    if (ImGui.Button("Load##GridBgLoad"))
                    {
                        Plugin.LoadGridBackgroundImage();
                    }
                    ImGui.SameLine();
                    if (ImGui.Button("Clear##GridBgClear"))
                    {
                        Settings.GridBackgroundImagePath = "";
                        Plugin.LoadGridBackgroundImage();
                    }

                    if (!string.IsNullOrWhiteSpace(Settings.GridBackgroundImagePath))
                    {
                        ImGui.PushItemWidth(180 * _scale);
                        ImGui.SliderFloat("Image Opacity", ref Settings.GridBackgroundImageAlpha, 0f, 1f, "%.2f");
                        ImGui.PopItemWidth();
                    }
                }
                ImGui.EndChild();
            }
            ImGui.EndChild();
        }

        private void DrawGlobalBorderSettingsTab()
        {
            ImGui.Text("These are the default border settings that will be");
            ImGui.Text("used when creating a new ring element.");
            ImGui.NewLine();

            ImGui.BeginChild("##GlobalBorderSettings", new Vector2(272 * _scale, 93 * _scale), true);
            {
                Settings.GlobalBorderSettings.Draw();
            }
            ImGui.EndChild();

            ImGui.NewLine();
            if (ImGui.Button("Apply to all existing elements", new Vector2(272, 30)))
            {
                _applyingGlobalBorderSettings = true;
            }

            if (_applyingGlobalBorderSettings)
            {
                var (didConfirm, didClose) = DrawHelper.DrawConfirmationModal("Apply?", "Are you sure you want to apply these border", "settings to all existing elements?", "There is no way to undo this!");

                if (didConfirm)
                {
                    foreach (Ring ring in Settings.Rings)
                    {
                        foreach (RingElement element in ring.Items)
                        {
                            element.Border = ItemBorder.GlobalBorderSettingsCopy();
                        }
                    }

                    Settings.Save(Settings);
                }

                if (didConfirm || didClose)
                {
                    _applyingGlobalBorderSettings = false;
                }
            }
        }

        private void DrawRingsTab()
        {
            // options
            ImGui.BeginChild("##Options", new Vector2(384 * _scale, 40 * _scale), true);
            {
                ImGui.Text("New");
                ImGui.SameLine();
                ImGui.PushFont(UiBuilder.IconFont);
                if (ImGui.Button(FontAwesomeIcon.Plus.ToIconString()))
                {
                    Ring newRing = new Ring($"Ring{Rings.Count + 1}", Vector4.One, new KeyBind(0), 150f, new Vector2(40));
                    Plugin.Settings.AddRing(newRing);
                }
                ImGui.PopFont();
                DrawHelper.SetTooltip("Adds a new empty Ring");

                ImGui.SameLine(0, 14 * _scale);
                ImGui.Text("Import");
                ImGui.SameLine();
                ImGui.PushFont(UiBuilder.IconFont);
                if (ImGui.Button(FontAwesomeIcon.Download.ToIconString()))
                {
                    string importString = ImGui.GetClipboardText();
                    List<Ring> newRings = ImportExportHelper.ImportRings(importString);

                    foreach (Ring ring in newRings)
                    {
                        Plugin.Settings.AddRing(ring);
                    }
                }
                ImGui.PopFont();
                DrawHelper.SetTooltip("Adds new Rings by importing them from the clipboard");

                ImGui.SameLine(0, 14 * _scale);
                ImGui.Text("Export");
                ImGui.SameLine();
                ImGui.PushFont(UiBuilder.IconFont);
                if (ImGui.Button(FontAwesomeIcon.Upload.ToIconString()))
                {
                    string exportString = ImportExportHelper.GenerateExportString(Rings);
                    ImGui.SetClipboardText(exportString);
                }
                ImGui.PopFont();
                DrawHelper.SetTooltip("Exports all Rings to the clipboard");

                ImGui.SameLine(0, 14 * _scale);
                if (ImGui.Button("From TPie"))
                {
                    _tpieSettingsPath = Settings.GetDefaultTPieSettingsPath();
                    _tpieImportStatus = "";
                    _openImportTPieModal = true;
                }
                DrawHelper.SetTooltip("Import rings and settings from an existing TPie Settings.json");
            }
            ImGui.EndChild();

            DrawImportTPieModal();

            var flags =
                ImGuiTableFlags.RowBg |
                ImGuiTableFlags.Borders |
                ImGuiTableFlags.BordersOuter |
                ImGuiTableFlags.BordersInner |
                ImGuiTableFlags.ScrollY |
                ImGuiTableFlags.SizingFixedSame;

            // rings
            if (ImGui.BeginTable("##Rings_Table", 5, flags, new Vector2(384 * _scale, 366 * _scale)))
            {
                ImGui.TableSetupColumn("Color", ImGuiTableColumnFlags.WidthStretch, 8, 0);
                ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthStretch, 25, 1);
                ImGui.TableSetupColumn("Keybind", ImGuiTableColumnFlags.WidthStretch, 29, 2);
                ImGui.TableSetupColumn("Actions", ImGuiTableColumnFlags.WidthStretch, 24, 3);
                ImGui.TableSetupColumn("Move", ImGuiTableColumnFlags.WidthStretch, 14, 4);

                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableHeadersRow();

                for (int i = 0; i < Rings.Count; i++)
                {
                    Ring ring = Rings[i];

                    ImGui.PushID(i);
                    ImGui.TableNextRow(ImGuiTableRowFlags.None, 28);

                    // color
                    if (ImGui.TableSetColumnIndex(0))
                    {
                        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 3 * _scale);

                        Vector3 color = new Vector3(ring.Color.X, ring.Color.Y, ring.Color.Z);
                        if (ImGui.ColorEdit3("", ref color, ImGuiColorEditFlags.NoInputs))
                        {
                            ring.Color = new Vector4(color.X, color.Y, color.Z, 1);
                        }
                    }

                    // name
                    if (ImGui.TableSetColumnIndex(1))
                    {
                        ImGui.Text(ring.Name);
                    }

                    // keybind
                    if (ImGui.TableSetColumnIndex(2))
                    {
                        if (ImGui.Button(ring.KeyBind.Description(), new Vector2(100, 24)))
                        {
                            Plugin.ShowKeyBindWindow(ImGui.GetMousePos(), ring);
                        }
                    }

                    // actions
                    if (ImGui.TableSetColumnIndex(3))
                    {
                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.Pen.ToIconString()))
                        {
                            Plugin.ShowRingSettingsWindow(RingWindowPos, ring);
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Edit Elements");

                        ImGui.SameLine();
                        ImGui.SetCursorPosX(ImGui.GetCursorPosX() - 3 * _scale);
                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.Upload.ToIconString()))
                        {
                            string exportString = ImportExportHelper.GenerateExportString(ring);
                            ImGui.SetClipboardText(exportString);
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Export to clipboard");

                        ImGui.SameLine();
                        ImGui.SetCursorPosX(ImGui.GetCursorPosX() - 3 * _scale);
                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.Trash.ToIconString()))
                        {
                            _removingRing = ring;
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Delete");
                    }

                    // move
                    if (ImGui.TableSetColumnIndex(4))
                    {
                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.ArrowUp.ToIconString()))
                        {
                            Ring tmp = Rings[i];

                            // circular?
                            if (i == 0)
                            {
                                Rings.Remove(tmp);
                                Rings.Add(tmp);
                            }
                            else
                            {
                                Rings[i] = Rings[i - 1];
                                Rings[i - 1] = tmp;
                            }
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Move up");

                        ImGui.SameLine();
                        ImGui.SetCursorPosX(ImGui.GetCursorPosX() - 3 * _scale);
                        ImGui.PushFont(UiBuilder.IconFont);
                        if (ImGui.Button(FontAwesomeIcon.ArrowDown.ToIconString()))
                        {
                            Ring tmp = Rings[i];

                            // circular?
                            if (i == Rings.Count - 1)
                            {
                                Rings.Remove(tmp);
                                Rings.Insert(0, tmp);
                            }
                            else
                            {
                                Rings[i] = Rings[i + 1];
                                Rings[i + 1] = tmp;
                            }
                        }
                        ImGui.PopFont();
                        DrawHelper.SetTooltip("Move down");
                    }

                    ImGui.PopID();
                }

                ImGui.EndTable();
            }

            if (_removingRing != null)
            {
                var (didConfirm, didClose) = DrawHelper.DrawConfirmationModal("Delete?", $"Are you sure you want to delete \"{_removingRing.Name}\"");

                if (didConfirm)
                {
                    Rings.Remove(_removingRing);
                    WotsitHelper.Instance?.Update();
                }

                if (didConfirm || didClose)
                {
                    _removingRing = null;
                }
            }
        }

        private void DrawImportTPieModal()
        {
            if (_openImportTPieModal)
            {
                ImGui.OpenPopup("Import from TPie");
                _openImportTPieModal = false;
            }

            Vector2 center = ImGui.GetMainViewport().GetCenter();
            ImGui.SetNextWindowPos(center, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));

            bool open = true;
            if (ImGui.BeginPopupModal("Import from TPie", ref open, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
            {
                ImGui.TextUnformatted("TPie Settings.json path:");
                ImGui.PushItemWidth(380 * _scale);
                ImGui.InputText("##TPiePath", ref _tpieSettingsPath, 512);
                ImGui.PopItemWidth();

                bool exists = !string.IsNullOrWhiteSpace(_tpieSettingsPath) && File.Exists(_tpieSettingsPath);
                if (exists)
                {
                    ImGui.TextColored(new Vector4(0.5f, 0.85f, 0.65f, 1f), "Found TPie Settings.json");
                }
                else
                {
                    ImGui.TextColored(new Vector4(0.9f, 0.45f, 0.45f, 1f), "File not found at this path");
                }

                if (!string.IsNullOrEmpty(_tpieImportStatus))
                {
                    ImGui.Spacing();
                    Vector4 col = _tpieImportOk ? new Vector4(0.5f, 0.85f, 0.65f, 1f) : new Vector4(0.9f, 0.45f, 0.45f, 1f);
                    ImGui.TextColored(col, _tpieImportStatus);
                }

                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();

                if (!exists) ImGui.BeginDisabled();
                if (ImGui.Button("Merge Rings", new Vector2(120 * _scale, 26 * _scale)))
                {
                    (_tpieImportOk, _tpieImportStatus) = Settings.ImportFromTPie(_tpieSettingsPath, replaceAll: false);
                }
                DrawHelper.SetTooltip("Adds TPie's rings to your current Cherry Pie rings.");

                ImGui.SameLine();
                if (ImGui.Button("Replace All", new Vector2(120 * _scale, 26 * _scale)))
                {
                    (_tpieImportOk, _tpieImportStatus) = Settings.ImportFromTPie(_tpieSettingsPath, replaceAll: true);
                }
                DrawHelper.SetTooltip("Replaces your rings and general/border settings with TPie's.");
                if (!exists) ImGui.EndDisabled();

                ImGui.SameLine();
                if (ImGui.Button("Close", new Vector2(120 * _scale, 26 * _scale)))
                {
                    ImGui.CloseCurrentPopup();
                }

                ImGui.EndPopup();
            }
        }
    }
}