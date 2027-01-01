using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CherryPie.Config;
using CherryPie.Helpers;
using CherryPie.Models.Elements;

namespace CherryPie.Models
{
    public enum RingLayoutMode
    {
        Radial = 0,
        Grid = 1
    }

    public enum RingPositionMode
    {
        Default = 0,
        AtCursor = 1,
        SetPosition = 2
    }

    public class Ring
    {
        public string Name;
        public RingLayoutMode LayoutMode = RingLayoutMode.Radial;
        public RingPositionMode PositionMode = RingPositionMode.Default;
        public Vector2 PositionOffset = Vector2.Zero;
        public bool AutoCenterCursor = false;
        public bool GridCenterAtCursor = false;
        public int GridColumns = 4;
        public float GridPadding = 8f;
        public bool GridCloseOnClick = false;
        public bool QuickCastOnRelease = true;
        public float Rotation;
        public float Radius;
        public Vector2 ItemSize;

        public KeyBind KeyBind;
        private KeyBind? _tmpKeyBind; // used for nested rings

        public bool DrawLine = true;
        public bool DrawSelectionBackground = true;
        public bool ShowTooltips = false;
        public bool PreventActionOnClose = false;

        private Vector4 _color = Vector4.One;
        public Vector4 Color
        {
            get => _color;
            set
            {
                _color = value;
                _baseColor = ImGui.ColorConvertFloat4ToU32(value);
                _lineColor = ImGui.ColorConvertFloat4ToU32(new Vector4(value.X, value.Y, value.Z, 0.5f));
            }
        }

        private uint _baseColor;
        private uint _lineColor;

        public List<RingElement> Items;
        public int QuickActionIndex = -1;

        private RingElement? QuickActionElement
        {
            get
            {
                if (LayoutMode == RingLayoutMode.Grid) { return null; }
                if (QuickActionIndex < 0 || QuickActionIndex >= Items.Count) { return null; }

                RingElement quickAction = Items[QuickActionIndex];
                if (!quickAction.IsValid()) { return null; }

                return quickAction;
            }
        }

        public bool Previewing { get; private set; } = false;
        public Vector2 CurrentRenderedCenter { get; private set; } = Vector2.Zero;

        public float GetPreviewHalfWidth()
        {
            if (LayoutMode == RingLayoutMode.Grid)
            {
                int itemCount = Math.Max(1, _validItems.Count > 0 ? _validItems.Count : Items.Count);
                int cols = Math.Clamp(GridColumns, 1, itemCount);
                float pad = Math.Clamp(GridPadding, 0f, 32f);
                float outerPad = Math.Clamp(Plugin.Settings.GridOuterPadding, 0f, 32f);
                return (outerPad * 2f + cols * ItemSize.X + (cols - 1) * pad) * 0.5f;
            }

            return Radius;
        }

        public bool IsActive { get; private set; } = false;
        public bool HasInventoryItems { get; private set; } = false;

        private readonly List<RingElement> _validItems = new List<RingElement>();
        private int _previousCount = 0;

        private Vector2? _center = null;
        private Vector2? _forcedCenter = null;

        private int _selectedIndex = -1;
        private int _lastClickedIndex = -1;
        private int _previewDragIndex = -1;
        private int _previewContextIndex = -1;
        private double _selectionStartTime = -1;
        private bool _quickActionSelected = false;
        private bool _canExecuteAction = true;

        private AnimationState _animState = AnimationState.Closed;
        private bool _animating = false;
        private double _animEndTime = -1;
        private double _animProgress = 0;
        private double _angleOffset = 0;
        private float[] _itemsDistanceScales = Array.Empty<float>();
        private float[] _itemsAlpha = Array.Empty<float>();
        private float[] _itemsAnimScales = Array.Empty<float>();
        private float[] _currentItemScales = Array.Empty<float>();
        private double[] _clickPulseTimes = Array.Empty<double>();
        private Vector2[] _itemPositions = Array.Empty<Vector2>();
        private float[] _itemScales = Array.Empty<float>();
        private Vector2 _currentLineEndPos = Vector2.Zero;
        private bool _hasLineEndPos = false;
        private double _lastDrawTime = 0;

        public Ring(string name, Vector4 color, KeyBind keyBind, float radius, Vector2 itemSize)
        {
            Name = name;
            Color = color;
            KeyBind = keyBind;
            Radius = radius;
            ItemSize = itemSize;

            Items = new List<RingElement>();
        }

        public void Preview(Vector2 position)
        {
            _center = position;
            if (!Previewing)
            {
                Previewing = true;
                RefreshValidItems();
                SetAnimState(AnimationState.Opened);
            }
        }

        public void EndPreview()
        {
            _previewDragIndex = -1;
            SetAnimState(AnimationState.Closed);
            Previewing = false;
        }

        public void MoveItem(int fromIndex, int toIndex)
        {
            if (fromIndex == toIndex || fromIndex < 0 || toIndex < 0 || fromIndex >= Items.Count || toIndex >= Items.Count)
                return;

            RingElement? quickAction = (QuickActionIndex >= 0 && QuickActionIndex < Items.Count) ? Items[QuickActionIndex] : null;
            RingElement moved = Items[fromIndex];
            Items.RemoveAt(fromIndex);
            Items.Insert(toIndex, moved);

            if (quickAction != null)
            {
                QuickActionIndex = Items.IndexOf(quickAction);
            }
        }

        public void ApplyTextDisplayToAll(bool drawText, bool onlyWhenSelected)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                switch (Items[i])
                {
                    case CommandElement c:
                        c.DrawText = drawText;
                        c.DrawTextOnlyWhenSelected = onlyWhenSelected;
                        break;
                    case GameMacroElement m:
                        m.DrawText = drawText;
                        m.DrawTextOnlyWhenSelected = onlyWhenSelected;
                        break;
                    case EmoteElement e:
                        e.DrawText = drawText;
                        e.DrawTextOnlyWhenSelected = onlyWhenSelected;
                        break;
                    case GearSetElement g:
                        g.DrawText = drawText;
                        g.DrawTextOnlyWhenSelected = onlyWhenSelected;
                        break;
                    case NestedRingElement n:
                        n.DrawText = drawText;
                        n.DrawTextOnlyWhenSelected = onlyWhenSelected;
                        break;
                    case ExtraElement x:
                        x.DrawText = drawText;
                        x.DrawTextOnlyWhenSelected = onlyWhenSelected;
                        break;
                }
            }

            Settings.Save(Plugin.Settings);
        }

        public void SetForcedCenter(Vector2? center)
        {
            _forcedCenter = center;
        }

        public int DuplicateItem(int index)
        {
            if (index < 0 || index >= Items.Count) return -1;
            RingElement? copy = Items[index].Clone();
            if (copy == null) return -1;

            int insertAt = index + 1;
            Items.Insert(insertAt, copy);
            if (QuickActionIndex >= insertAt)
            {
                QuickActionIndex++;
            }
            RefreshValidItems();
            Settings.Save(Plugin.Settings);
            return insertAt;
        }

        public void RemoveItem(int index)
        {
            if (index < 0 || index >= Items.Count) return;

            Items.RemoveAt(index);
            if (QuickActionIndex == index)
            {
                QuickActionIndex = -1;
            }
            else if (QuickActionIndex > index)
            {
                QuickActionIndex--;
            }
            RefreshValidItems();
            Settings.Save(Plugin.Settings);
        }

        private void DrawPreviewContextMenu()
        {
            if (!Previewing) return;

            if (ImGui.BeginPopup("##PreviewItemCtx"))
            {
                if (_previewContextIndex >= 0 && _previewContextIndex < _validItems.Count)
                {
                    RingElement target = _validItems[_previewContextIndex];
                    int rawIdx = Items.IndexOf(target);

                    if (target is not SpacerElement && ImGui.MenuItem("Edit"))
                    {
                        Plugin.ShowElementWindow(ImGui.GetMousePos(), this, target);
                    }

                    if (rawIdx >= 0 && ImGui.MenuItem("Duplicate"))
                    {
                        DuplicateItem(rawIdx);
                    }

                    if (rawIdx >= 0 && ImGui.MenuItem("Delete"))
                    {
                        RemoveItem(rawIdx);
                    }
                }
                ImGui.EndPopup();
            }
        }

        private void HandlePreviewDrag(int hoveredIndex)
        {
            if (_previewDragIndex < 0)
            {
                if (hoveredIndex >= 0 && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                {
                    _previewDragIndex = hoveredIndex;
                }
                return;
            }

            if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
            {
                if (hoveredIndex >= 0 &&
                    hoveredIndex != _previewDragIndex &&
                    _previewDragIndex < _validItems.Count &&
                    hoveredIndex < _validItems.Count)
                {
                    int fromRaw = Items.IndexOf(_validItems[_previewDragIndex]);
                    int toRaw = Items.IndexOf(_validItems[hoveredIndex]);
                    if (fromRaw >= 0 && toRaw >= 0)
                    {
                        MoveItem(fromRaw, toRaw);
                        RefreshValidItems();
                        _previewDragIndex = hoveredIndex;
                    }
                }
            }
            else
            {
                _previewDragIndex = -1;
                Settings.Save(Plugin.Settings);
            }
        }

        private void RefreshValidItems()
        {
            bool hasItems = false;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i] is ItemElement)
                {
                    hasItems = true;
                    break;
                }
            }

            HasInventoryItems = hasItems;
            if (hasItems)
            {
                ItemsHelper.Instance?.EnsureFresh();
            }

            RingElement? quickAction = QuickActionElement;
            _validItems.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                RingElement item = Items[i];
                if (LayoutMode == RingLayoutMode.Radial && item is SpacerElement)
                {
                    continue;
                }
                if (item != quickAction && item.IsValid())
                {
                    _validItems.Add(item);
                }
            }

            if (_previousCount != _validItems.Count)
            {
                SetAnimState(_animState);
                _previousCount = _validItems.Count;
            }
        }

        public bool Update()
        {
            if (Previewing)
            {
                RefreshValidItems();
                return true;
            }

            KeyBind currentKeyBind = CurrentKeybind();

            // click to select in toggle mode (Radial only; Grid handles clicks directly inside DrawGrid)
            if (LayoutMode == RingLayoutMode.Radial &&
                currentKeyBind.Toggle &&
                IsActive &&
                ImGui.GetIO().MouseClicked[0] &&
                ((_selectedIndex >= 0 && _selectedIndex < _validItems.Count) || _quickActionSelected))
            {
                _canExecuteAction = true;
                currentKeyBind.Deactivate();
            }

            if (!currentKeyBind.IsActive())
            {
                IsActive = false;
                return false;
            }

            RefreshValidItems();
            if (currentKeyBind.Toggle)
            {
                // Grid in Toggle mode executes on click, not on close.
                _canExecuteAction = LayoutMode == RingLayoutMode.Radial && !PreventActionOnClose;
            }
            else
            {
                // Hold mode: only trigger hovered button on key release if QuickCastOnRelease is enabled.
                _canExecuteAction = QuickCastOnRelease;
            }

            IsActive = _validItems.Count > 0;
            return IsActive;
        }

        private bool ResolveAppearAtCursor() => PositionMode switch
        {
            RingPositionMode.AtCursor => true,
            RingPositionMode.SetPosition => false,
            _ => Plugin.Settings.AppearAtCursor
        };

        private Vector2 ResolvePositionOffset() => PositionMode == RingPositionMode.SetPosition
            ? PositionOffset
            : Plugin.Settings.CenterPositionOffset;

        private bool ResolveAutoCenterCursor() => PositionMode == RingPositionMode.SetPosition
            ? AutoCenterCursor
            : Plugin.Settings.AutoCenterCursor;

        private bool ResolveGridCenterAtCursor() => PositionMode == RingPositionMode.AtCursor
            ? GridCenterAtCursor
            : Plugin.Settings.GridCenterAtCursor;

        public void Draw(string id)
        {
            if (!Previewing && CheckNestedRingSelection())
            {
                return;
            }

            if (!Previewing && !IsActive)
            {
                if (_canExecuteAction)
                {
                    if ((_animState == AnimationState.Opened || (LayoutMode == RingLayoutMode.Grid && _animState == AnimationState.Opening)) &&
                        _center != null &&
                        _selectedIndex >= 0 &&
                        _selectedIndex < _validItems.Count &&
                        _selectedIndex != _lastClickedIndex)
                    {
                        _validItems[_selectedIndex].ExecuteAction();
                    }
                    else if ((_animState == AnimationState.Opened || _animState == AnimationState.Opening) &&
                        _center != null &&
                        _quickActionSelected)
                    {
                        QuickActionElement?.ExecuteAction();
                    }
                }

                if (_animState != AnimationState.Closing && _animState != AnimationState.Closed)
                {
                    SetAnimState(AnimationState.Closing);
                }
            }

            Vector2 mousePos = ImGui.GetMousePos();

            // detect start
            if (!Previewing && IsActive && (_animState == AnimationState.Closed || _animState == AnimationState.Closing))
            {
                if (_animState == AnimationState.Closed)
                {
                    _lastClickedIndex = -1;
                    _selectedIndex = -1;

                    if (_forcedCenter.HasValue)
                    {
                        _center = _forcedCenter.Value;
                        _forcedCenter = null;
                    } 
                    else 
                    {
                        bool appearAtCursor = ResolveAppearAtCursor();
                        _center = appearAtCursor ?
                            mousePos :
                            ImGui.GetMainViewport().Size / 2f + ResolvePositionOffset();

                        // move cursor?
                        if (LayoutMode == RingLayoutMode.Radial && !appearAtCursor && ResolveAutoCenterCursor())
                        {
                            CursorHelper.SetCursorPosition(_center.Value);
                        }
                    }
                }

                SetAnimState(AnimationState.Opening);
            }

            // animate
            UpdateAnimation();

            if (_animState == AnimationState.Closed) return;

            if (LayoutMode == RingLayoutMode.Grid)
            {
                DrawGrid(id, mousePos);
                return;
            }

            int count = _validItems.Count;
            Vector2 center = _center!.Value;
            CurrentRenderedCenter = center;
            Vector2 margin = new Vector2(400, 400);
            Vector2 radius = new Vector2(Radius);
            Vector2 pos = ValidatedPosition(center - radius - margin);
            Vector2 size = ValidatedSize(pos, radius * 2 + margin * 2);

            // create window
            ImGuiHelpers.ForceNextWindowMainViewport();

            ImGui.SetNextWindowPos(pos, Previewing ? ImGuiCond.Always : ImGuiCond.Appearing);
            ImGui.SetNextWindowSize(radius * 2 + margin * 2, ImGuiCond.Always);
            ImGui.SetNextWindowBgAlpha(0);

            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);

            ImGuiWindowFlags flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoFocusOnAppearing;
            if (!Previewing && !Plugin.Settings.EnableQuickSettings && !CurrentKeybind().Toggle)
            {
                flags |= ImGuiWindowFlags.NoInputs;
            }

            if (!ImGui.Begin($"CherryPie_{id}", flags))
            {
                ImGui.End();
                ImGui.PopStyleVar();
                return;
            }

            // quick settings
            if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Right))
            {
                Plugin.ShowRingSettingsWindowInCursor(this);
            }

            ImDrawListPtr drawList = ImGui.GetWindowDrawList();

            // bg
            if (Plugin.Settings.DrawRingBackground)
            {
                IDalamudTextureWrap? bg = Plugin.RingBackground?.GetWrapOrDefault();
                if (bg != null)
                {
                    Vector2 bgSize = new Vector2(Radius * 1.3f);
                    uint c = ImGui.ColorConvertFloat4ToU32(new Vector4(1, 1, 1, (float)_animProgress));
                    drawList.AddImage(bg.Handle, center - bgSize, center + bgSize, Vector2.Zero, Vector2.One, c);
                }
            }

            // elements
            float r = Radius - ItemSize.Y;
            double step = (Math.PI * 2) / count;

            float distanceToCenter = (mousePos - center).Length();
            if (distanceToCenter > r)
            {
                mousePos = center + Vector2.Normalize(mousePos - center) * r;
            }

            if (_itemPositions.Length < count)
            {
                _itemPositions = new Vector2[count];
                _itemScales = new float[count];
            }
            Vector2[] itemPositions = _itemPositions;
            float[] itemScales = _itemScales;

            float rotation = (float)(Rotation * (Math.PI / 180f));
            float minDistance = float.MaxValue;

            int previousSelection = _selectedIndex;
            _selectedIndex = -1;

            int index = 0;

            for (double a = 0; a < Math.PI * 2; a += step)
            {
                if (index >= count) break;

                double angle = a + _angleOffset + rotation;
                float d = r * _itemsDistanceScales[index];
                double x = center.X + d * Math.Cos(angle);
                double y = center.Y + d * Math.Sin(angle);

                itemPositions[index] = new Vector2((float)x, (float)y);

                if (_animState == AnimationState.Opened)
                {
                    float distance = (itemPositions[index] - mousePos).Length();
                    if (distance < minDistance)
                    {
                        bool selected = distance <= ItemSize.Y * 2;
                        _selectedIndex = selected ? index : _selectedIndex;
                        minDistance = selected ? distance : minDistance;
                    }

                    itemScales[index] = distance > 200 ? 1f : Math.Clamp(2f - (distance * 2f / 200), 1f, 2f);
                }
                else
                {
                    itemScales[index] = 1f;
                }

                index++;
            }

            double now = ImGui.GetTime();
            float dt = _lastDrawTime > 0 ? (float)Math.Clamp(now - _lastDrawTime, 0.0, 0.05) : 0.016f;
            _lastDrawTime = now;

            // center and line
            uint color = !Previewing && _selectedIndex >= 0 ? _baseColor : _lineColor;
            if (DrawLine)
            {
                drawList.AddCircleFilled(center, 10, color);

                if (!Previewing && _animState == AnimationState.Opened)
                {
                    Vector2 targetEndPos = _selectedIndex >= 0 ? itemPositions[_selectedIndex] : mousePos;
                    if (!_hasLineEndPos)
                    {
                        _currentLineEndPos = targetEndPos;
                        _hasLineEndPos = true;
                    }
                    else
                    {
                        _currentLineEndPos = EasingHelper.Damp(_currentLineEndPos, targetEndPos, 24f, dt);
                    }

                    Vector2 diff = _currentLineEndPos - center;
                    if (diff.LengthSquared() > 1f)
                    {
                        Vector2 direction = Vector2.Normalize(diff);
                        Vector2 startPos = center + direction * 9.5f;
                        drawList.AddLine(startPos, _currentLineEndPos, color, 4);

                        Vector2 endCircleCenter = _currentLineEndPos + direction * 3;
                        drawList.AddCircleFilled(endCircleCenter, 4, color);
                    }
                }
            }

            // items
            int previewHovered = -1;
            if (Previewing)
            {
                float bestDist = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    float dist = (itemPositions[i] - mousePos).Length();
                    if (dist <= MathF.Max(ItemSize.X, ItemSize.Y) * 0.65f && dist < bestDist)
                    {
                        bestDist = dist;
                        previewHovered = i;
                    }
                }
                HandlePreviewDrag(previewHovered);
                if (previewHovered >= 0 && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                {
                    _previewContextIndex = previewHovered;
                    ImGui.OpenPopup("##PreviewItemCtx");
                }
            }

            float hoverMax = Math.Clamp(Plugin.Settings.HoverScale, 1f, 2f);
            for (int i = 0; i < count; i++)
            {
                bool isDragged = Previewing && i == _previewDragIndex;
                bool selected =
                    !Previewing &&
                    _animState == AnimationState.Opened && i == _selectedIndex;

                float targetHoverScale = isDragged ? 1.15f : 1f;
                if (!Previewing && Plugin.Settings.AnimateIconSizes)
                {
                    float proxT = Math.Clamp(itemScales[i] - 1f, 0f, 1f);
                    targetHoverScale = selected
                        ? hoverMax
                        : 1f + (hoverMax - 1f) * proxT * 0.45f;
                }

                _currentItemScales[i] = EasingHelper.Damp(_currentItemScales[i], targetHoverScale, 18f, dt);
                float finalScale = Math.Max(0.01f, _currentItemScales[i] * _itemsAnimScales[i]);
                uint selectionColor = (DrawSelectionBackground || isDragged) ? _baseColor : 0u;

                _validItems[i].Draw(itemPositions[i], ItemSize, finalScale, selected || isDragged, selectionColor, _itemsAlpha[i], ShowTooltips, drawList);
            }

            // quick action
            if (QuickActionElement != null)
            {
                _quickActionSelected = _selectedIndex == -1 && !Previewing && distanceToCenter <= ItemSize.Y * 2;
                float alpha = _itemsAlpha.Length > 0 ? _itemsAlpha[0] : 1f;
                uint selectionColor = DrawSelectionBackground && alpha >= 1f ? _baseColor : 0u;
                float scale = !Previewing && Plugin.Settings.AnimateIconSizes && itemScales.Length > 0 && _quickActionSelected ? hoverMax : 1f;

                QuickActionElement.Draw(center, ItemSize, scale, _quickActionSelected, selectionColor, alpha, ShowTooltips, drawList);
            }

            if (previousSelection != _selectedIndex && _selectedIndex >= 0)
            {
                _selectionStartTime = ImGui.GetTime();
            }

            DrawPreviewContextMenu();

            ImGui.End();
            ImGui.PopStyleVar();
        }

        private void DrawGrid(string id, Vector2 mousePos)
        {
            int count = _validItems.Count;
            if (count == 0) return;

            int cols = Math.Clamp(GridColumns, 1, Math.Max(1, count));
            int rows = (count + cols - 1) / cols;

            float pad = Math.Clamp(GridPadding, 0f, 32f);
            float outerPad = Math.Clamp(Plugin.Settings.GridOuterPadding, 0f, 32f);
            float hoverMax = Math.Clamp(Plugin.Settings.HoverScale, 1f, 2f);
            float hoverMargin = MathF.Max(ItemSize.X, ItemSize.Y) * (hoverMax - 1f) * 0.5f + 6f;

            Ring? parentRing = !Previewing ? Plugin.RingsManager?.CurrentParentRing : null;
            bool showHeader = parentRing != null && Plugin.Settings.GridShowNestedHeader;
            float headerH = showHeader ? (24f * ImGuiHelpers.GlobalScale + 6f) : 0f;

            float panelW = outerPad * 2f + cols * ItemSize.X + (cols - 1) * pad;
            float panelH = outerPad * 2f + headerH + rows * ItemSize.Y + (rows - 1) * pad;

            Vector2 anchor = _center!.Value;
            Vector2 screenSize = ImGui.GetMainViewport().Size;

            Vector2 panelPos;
            bool gridAppearAtCursor = ResolveAppearAtCursor();
            if (Previewing || !gridAppearAtCursor || ResolveGridCenterAtCursor())
            {
                panelPos = anchor - new Vector2(panelW * 0.5f, panelH * 0.5f);
            }
            else
            {
                // Summon beside the cursor (to the right & slightly down, flipping if near screen edge)
                panelPos = anchor + new Vector2(18f, 10f);
                if (panelPos.X + panelW + hoverMargin > screenSize.X)
                {
                    panelPos.X = anchor.X - panelW - 18f;
                }
                if (panelPos.Y + panelH + hoverMargin > screenSize.Y)
                {
                    panelPos.Y = screenSize.Y - panelH - hoverMargin - 4f;
                }
            }

            panelPos.X = Math.Clamp(panelPos.X, hoverMargin + 4f, Math.Max(hoverMargin + 4f, screenSize.X - panelW - hoverMargin - 4f));
            panelPos.Y = Math.Clamp(panelPos.Y, hoverMargin + 4f, Math.Max(hoverMargin + 4f, screenSize.Y - panelH - hoverMargin - 4f));
            CurrentRenderedCenter = panelPos + new Vector2(panelW * 0.5f, panelH * 0.5f);

            float rawP = (float)Math.Clamp(_animProgress, 0.0, 1.0);
            float easedP = _animating ? EasingHelper.Ease(rawP, Plugin.Settings.AnimationEasing) : (_animState == AnimationState.Opened ? 1f : 0f);
            float panelAlpha = Math.Clamp(easedP, 0f, 1f);
            float slideOffsetY = _animating ? (1f - easedP) * 10f : 0f;

            Vector2 drawPanelPos = new Vector2(panelPos.X, panelPos.Y + slideOffsetY);
            Vector2 winPos = drawPanelPos - new Vector2(hoverMargin);
            Vector2 winSize = new Vector2(panelW + hoverMargin * 2f, panelH + hoverMargin * 2f);

            ImGuiHelpers.ForceNextWindowMainViewport();
            ImGui.SetNextWindowPos(winPos, ImGuiCond.Always);
            ImGui.SetNextWindowSize(winSize, ImGuiCond.Always);
            ImGui.SetNextWindowBgAlpha(0);

            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);

            ImGuiWindowFlags flags =
                ImGuiWindowFlags.NoTitleBar |
                ImGuiWindowFlags.NoMove |
                ImGuiWindowFlags.NoResize |
                ImGuiWindowFlags.NoScrollbar |
                ImGuiWindowFlags.NoScrollWithMouse |
                ImGuiWindowFlags.NoFocusOnAppearing;

            if (!ImGui.Begin($"CherryPie_Grid_{id}", flags))
            {
                ImGui.End();
                ImGui.PopStyleVar(2);
                return;
            }

            if (!Previewing && Plugin.Settings.EnableQuickSettings && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Right))
            {
                Plugin.ShowRingSettingsWindowInCursor(this);
            }

            ImDrawListPtr drawList = ImGui.GetWindowDrawList();

            // Customizable grid card backdrop, optional image, and border
            Settings s = Plugin.Settings;
            float cornerRadius = Math.Clamp(s.GridCornerRadius, 0f, 32f);
            Vector2 panelEnd = drawPanelPos + new Vector2(panelW, panelH);

            if (s.GridDrawShadow)
            {
                uint shadowCol = ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.35f * panelAlpha));
                drawList.AddRectFilled(drawPanelPos + new Vector2(0f, 4f), panelEnd + new Vector2(0f, 4f), shadowCol, cornerRadius);
            }

            Vector4 bg = s.GridBgColor;
            if (bg.W > 0.001f)
            {
                uint bgCol = ImGui.ColorConvertFloat4ToU32(new Vector4(bg.X, bg.Y, bg.Z, bg.W * panelAlpha));
                drawList.AddRectFilled(drawPanelPos, panelEnd, bgCol, cornerRadius);
            }

            IDalamudTextureWrap? bgImg = Plugin.GridBackgroundImage?.GetWrapOrDefault();
            if (bgImg != null && s.GridBackgroundImageAlpha > 0.001f)
            {
                uint imgCol = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, Math.Clamp(s.GridBackgroundImageAlpha, 0f, 1f) * panelAlpha));
                drawList.AddImageRounded(bgImg.Handle, drawPanelPos, panelEnd, Vector2.Zero, Vector2.One, imgCol, cornerRadius);
            }

            float borderThick = Math.Clamp(s.GridBorderThickness, 0f, 6f);
            if (borderThick > 0f)
            {
                Vector4 b = s.GridUseRingColorForBorder
                    ? new Vector4(_color.X, _color.Y, _color.Z, s.GridBorderColor.W)
                    : s.GridBorderColor;
                if (b.W > 0.001f)
                {
                    uint borderCol = ImGui.ColorConvertFloat4ToU32(new Vector4(b.X, b.Y, b.Z, b.W * panelAlpha));
                    drawList.AddRect(drawPanelPos, panelEnd, borderCol, cornerRadius, ImDrawFlags.None, borderThick);
                }
            }

            double now = ImGui.GetTime();
            float dt = _lastDrawTime > 0 ? (float)Math.Clamp(now - _lastDrawTime, 0.0, 0.05) : 0.016f;
            _lastDrawTime = now;

            int previousSelection = _selectedIndex;
            _selectedIndex = -1;
            int previewHovered = -1;

            bool canInteract = !Previewing && (_animState == AnimationState.Opened || _animState == AnimationState.Opening);

            // Optional slim nested header with Back button
            if (showHeader)
            {
                float uiScale = ImGuiHelpers.GlobalScale;
                float barH = 22f * uiScale;
                Vector2 barMin = drawPanelPos + new Vector2(outerPad, outerPad * 0.7f);
                Vector2 backSize = new Vector2(24f * uiScale, barH);
                Vector2 backMax = barMin + backSize;
                bool backHovered = canInteract &&
                    mousePos.X >= barMin.X && mousePos.X <= backMax.X &&
                    mousePos.Y >= barMin.Y && mousePos.Y <= backMax.Y;

                uint backBg = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, (backHovered ? 0.22f : 0.10f) * panelAlpha));
                drawList.AddRectFilled(barMin, backMax, backBg, 5f * uiScale);

                uint textCol = ImGui.ColorConvertFloat4ToU32(new Vector4(0.93f, 0.91f, 0.96f, panelAlpha));
                Vector2 arrowSize = ImGui.CalcTextSize("<");
                drawList.AddText(barMin + (backSize - arrowSize) * 0.5f, textCol, "<");

                Vector2 titlePos = new Vector2(backMax.X + 8f * uiScale, barMin.Y + (barH - ImGui.GetTextLineHeight()) * 0.5f);
                drawList.AddText(titlePos, textCol, Name);

                uint sepCol = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.10f * panelAlpha));
                float sepY = drawPanelPos.Y + outerPad + headerH - 4f;
                drawList.AddLine(new Vector2(drawPanelPos.X + outerPad, sepY), new Vector2(panelEnd.X - outerPad, sepY), sepCol, 1f);

                if (backHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                {
                    Plugin.RingsManager?.GoBackToParent(_center, CurrentKeybind());
                    ImGui.End();
                    ImGui.PopStyleVar(2);
                    return;
                }
            }

            // First pass: hit-test and compute tile centers
            if (_itemPositions.Length < count)
            {
                _itemPositions = new Vector2[count];
                _itemScales = new float[count];
            }

            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                float cx = drawPanelPos.X + outerPad + col * (ItemSize.X + pad) + ItemSize.X * 0.5f;
                float cy = drawPanelPos.Y + outerPad + headerH + row * (ItemSize.Y + pad) + ItemSize.Y * 0.5f;
                _itemPositions[i] = new Vector2(cx, cy);

                if (canInteract || Previewing)
                {
                    bool isSpacer = _validItems[i] is SpacerElement;
                    if (!Previewing && isSpacer) continue;

                    Vector2 min = new Vector2(cx - ItemSize.X * 0.5f - pad * 0.35f, cy - ItemSize.Y * 0.5f - pad * 0.35f);
                    Vector2 max = new Vector2(cx + ItemSize.X * 0.5f + pad * 0.35f, cy + ItemSize.Y * 0.5f + pad * 0.35f);
                    if (mousePos.X >= min.X && mousePos.X <= max.X && mousePos.Y >= min.Y && mousePos.Y <= max.Y)
                    {
                        if (Previewing) previewHovered = i;
                        else _selectedIndex = i;
                    }
                }
            }

            if (Previewing)
            {
                HandlePreviewDrag(previewHovered);
                if (previewHovered >= 0 && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                {
                    _previewContextIndex = previewHovered;
                    ImGui.OpenPopup("##PreviewItemCtx");
                }
            }

            if (previousSelection != _selectedIndex)
            {
                _lastClickedIndex = -1;
                if (_selectedIndex >= 0)
                {
                    _selectionStartTime = now;
                }
            }

            // Handle left-click on a hovered tile:
            // - Toggle mode: executes the item; stays open unless GridCloseOnClick is enabled.
            // - Hold (quick-cast) mode: executes the item while keeping the window open!
            if (canInteract && _selectedIndex >= 0 && _selectedIndex < count && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                if (_clickPulseTimes.Length > _selectedIndex)
                {
                    _clickPulseTimes[_selectedIndex] = now;
                }

                RingElement clicked = _validItems[_selectedIndex];
                if (clicked is NestedRingElement nested && nested.GetRing() is Ring targetRing)
                {
                    targetRing.SetTemporalKeybind(CurrentKeybind());
                    Plugin.RingsManager?.ForceRing(targetRing, this);
                    _selectionStartTime = -1;
                    if (nested.KeepCenter && _center.HasValue)
                    {
                        targetRing._forcedCenter = _center;
                    }
                }
                else
                {
                    clicked.ExecuteAction();
                    _lastClickedIndex = _selectedIndex;

                    if (CurrentKeybind().Toggle && GridCloseOnClick)
                    {
                        _canExecuteAction = false;
                        CurrentKeybind().Deactivate();
                    }
                }
            }

            // Second pass: draw non-selected tiles first, then hovered/dragged tile on top so hover zoom never clips under neighbors
            drawList.PushClipRectFullScreen();
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    bool isDragged = Previewing && i == _previewDragIndex;
                    bool isPreviewHover = Previewing && i == previewHovered && _previewDragIndex < 0;
                    bool selected = !Previewing && i == _selectedIndex;
                    bool topPass = selected || isDragged;
                    if ((pass == 0 && topPass) || (pass == 1 && !topPass)) continue;

                    float targetScale = isDragged
                        ? 1.15f
                        : (isPreviewHover ? 1.06f : ((!Previewing && Plugin.Settings.AnimateIconSizes && selected) ? hoverMax : 1f));
                    _currentItemScales[i] = EasingHelper.Damp(_currentItemScales[i], targetScale, 20f, dt);

                    // Tactile click press-bounce + flash pulse
                    float clickScaleMul = 1f;
                    float clickFlashAlpha = 0f;
                    if (_clickPulseTimes.Length > i && _clickPulseTimes[i] > 0)
                    {
                        float age = (float)(now - _clickPulseTimes[i]);
                        const float pulseDuration = 0.18f;
                        if (age >= pulseDuration)
                        {
                            _clickPulseTimes[i] = -1;
                        }
                        else
                        {
                            float t = age / pulseDuration;
                            clickScaleMul = 1f - 0.14f * MathF.Sin(t * MathF.PI);
                            clickFlashAlpha = (1f - t) * 0.42f;
                        }
                    }

                    float animScale = _itemsAnimScales.Length > i ? _itemsAnimScales[i] : 1f;
                    float alpha = _itemsAlpha.Length > i ? _itemsAlpha[i] : panelAlpha;
                    float finalScale = Math.Max(0.01f, _currentItemScales[i] * animScale * clickScaleMul);

                    uint selectionColor = (DrawSelectionBackground || isDragged) ? _baseColor : 0u;
                    if (_validItems[i] is SpacerElement spacer)
                    {
                        if (Previewing)
                        {
                            spacer.DrawPreviewPlaceholder(_itemPositions[i], ItemSize, finalScale, isDragged || isPreviewHover, selectionColor, alpha, drawList);
                        }
                    }
                    else
                    {
                        _validItems[i].Draw(
                            _itemPositions[i],
                            ItemSize,
                            finalScale,
                            selected || isDragged,
                            selectionColor,
                            alpha,
                            ShowTooltips && !Previewing,
                            drawList
                        );
                    }

                    if (clickFlashAlpha > 0.001f)
                    {
                        Vector2 half = (ItemSize * finalScale) * 0.5f;
                        uint flashCol = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, clickFlashAlpha));
                        float flashRadius = MathF.Max(_validItems[i].Border.Radius * finalScale, MathF.Min(ItemSize.X, ItemSize.Y) * finalScale * 0.14f);
                        drawList.AddRectFilled(
                            _itemPositions[i] - half,
                            _itemPositions[i] + half,
                            flashCol,
                            flashRadius
                        );
                    }
                }
            }
            drawList.PopClipRect();

            DrawPreviewContextMenu();

            ImGui.End();
            ImGui.PopStyleVar(2);
        }

        public void CancelClose()
        {
            _canExecuteAction = false;
            _selectedIndex = -1;
            _lastClickedIndex = -1;
            CurrentKeybind().Deactivate();
            if (!Previewing && _animState != AnimationState.Closed && _animState != AnimationState.Closing)
            {
                SetAnimState(AnimationState.Closing);
            }
        }

        private Vector2 ValidatedPosition(Vector2 pos)
        {
            Vector2 screenSize = ImGui.GetMainViewport().Size;
            return new Vector2(Math.Max(0, pos.X), Math.Min(screenSize.Y, pos.Y));
        }

        private Vector2 ValidatedSize(Vector2 pos, Vector2 size)
        {
            Vector2 endPos = ValidatedPosition(pos + size);
            return endPos - pos;
        }

        private bool CheckNestedRingSelection()
        {
            if (_selectedIndex < 0 || _selectedIndex >= _validItems.Count || _selectionStartTime == -1)
            {
                return false;
            }

            NestedRingElement? nestedRing = _validItems[_selectedIndex] as NestedRingElement;
            if (nestedRing == null || nestedRing.GetRing() == null)
            {
                return false;
            }

            if (!nestedRing.ClickToActivate)
            {
                double now = ImGui.GetTime();
                if (now - _selectionStartTime < nestedRing.ActivationTime)
                {
                    return false;
                }
            }
            else
            {
                if (!ImGui.GetIO().MouseClicked[0])
                {
                    return false;
                }
            }

            Ring? ring = nestedRing.GetRing();
            if (ring != null)
            {
                ring.SetTemporalKeybind(CurrentKeybind());

                Plugin.RingsManager?.ForceRing(ring, this);
                _selectionStartTime = -1;

                if (nestedRing.KeepCenter && _center.HasValue)
                {
                    ring._forcedCenter = _center;
                }
            }

            return true;
        }

        #region keybind
        public void SetTemporalKeybind(KeyBind? keybind)
        {
            _tmpKeyBind = keybind;
        }

        private KeyBind CurrentKeybind()
        {
            return _tmpKeyBind ?? KeyBind;
        }
        #endregion

        #region anim

        public bool IsClosed()
        {
            return _animState == AnimationState.Closed;
        }

        public void ForceClose()
        {
            if (!Previewing && _animState != AnimationState.Closed && _animState != AnimationState.Closing)
            {
                SetAnimState(AnimationState.Closed);
            }
        }

        private void SetAnimState(AnimationState state)
        {
            float animDuration = Plugin.Settings.AnimationDuration;
            if (Plugin.Settings.AnimationType == RingAnimationType.None || animDuration == 0)
            {
                if (state == AnimationState.Opening) { state = AnimationState.Opened; }
                else if (state == AnimationState.Closing) { state = AnimationState.Closed; }
            }

            _animState = state;

            int count = _validItems.Count;
            if (_itemsDistanceScales.Length != count)
            {
                _itemsDistanceScales = count == 0 ? Array.Empty<float>() : new float[count];
                _itemsAlpha = count == 0 ? Array.Empty<float>() : new float[count];
                _itemsAnimScales = count == 0 ? Array.Empty<float>() : new float[count];
                _currentItemScales = count == 0 ? Array.Empty<float>() : new float[count];
                _clickPulseTimes = count == 0 ? Array.Empty<double>() : new double[count];
                for (int i = 0; i < count; i++)
                {
                    _itemsAnimScales[i] = 1f;
                    _currentItemScales[i] = 1f;
                    _clickPulseTimes[i] = -1;
                }
            }

            // opened
            if (state == AnimationState.Opened || state == AnimationState.Closed)
            {
                _animEndTime = -1;
                _animProgress = state == AnimationState.Opened ? 1 : 0;
                _animating = false;
                _angleOffset = 0;

                float v = state == AnimationState.Opened ? 1f : 0f;
                for (int i = 0; i < count; i++)
                {
                    _itemsDistanceScales[i] = v;
                    _itemsAlpha[i] = v;
                    _itemsAnimScales[i] = v;
                    if (state == AnimationState.Closed)
                    {
                        _currentItemScales[i] = 1f;
                    }
                }

                if (state == AnimationState.Closed)
                {
                    _center = null;
                    _hasLineEndPos = false;
                }
                return;
            }


            double p = state == AnimationState.Opening ? 1 - _animProgress : _animProgress;
            _animEndTime = ImGui.GetTime() + (animDuration * p);

            _animating = true;
        }

        private void UpdateAnimation()
        {
            if (!_animating) { return; }

            double now = ImGui.GetTime();
            int count = _validItems.Count;

            float animDuration = Plugin.Settings.AnimationDuration;
            if (now > _animEndTime)
            {
                _animProgress = _animState == AnimationState.Opening ? 1 : 0;
            }
            else
            {
                _animProgress = Math.Min(1, (_animEndTime - now) / animDuration);
                if (_animState == AnimationState.Opening)
                {
                    _animProgress = 1 - _animProgress;
                }
            }

            RingAnimationType type = Plugin.Settings.AnimationType;
            RingEasingType easing = Plugin.Settings.AnimationEasing;
            float rawP = (float)Math.Clamp(_animProgress, 0.0, 1.0);
            float easedP = EasingHelper.Ease(rawP, easing);
            float clampedAlpha = Math.Clamp(easedP, 0f, 1f);

            // pop (radial bloom from center + smooth scale-in)
            if (type == RingAnimationType.Pop)
            {
                _angleOffset = 0;
                float dist = 0.25f + 0.75f * easedP;
                float itemScale = 0.55f + 0.45f * easedP;

                for (int i = 0; i < count; i++)
                {
                    _itemsDistanceScales[i] = dist;
                    _itemsAlpha[i] = clampedAlpha;
                    _itemsAnimScales[i] = itemScale;
                }
            }

            // bloom (staggered pop with gentle twist)
            else if (type == RingAnimationType.Bloom)
            {
                _angleOffset = -0.35f * (1f - easedP);
                float staggerSpan = 0.35f;
                float itemWindow = 1f - staggerSpan;

                for (int i = 0; i < count; i++)
                {
                    float start = count > 1 ? (i / (float)(count - 1)) * staggerSpan : 0f;
                    float localT = Math.Clamp((rawP - start) / itemWindow, 0f, 1f);
                    float localEased = EasingHelper.Ease(localT, easing);

                    _itemsDistanceScales[i] = 0.35f + 0.65f * localEased;
                    _itemsAlpha[i] = Math.Clamp(localEased, 0f, 1f);
                    _itemsAnimScales[i] = 0.5f + 0.5f * localEased;
                }
            }

            // spiral
            else if (type == RingAnimationType.Spiral)
            {
                _angleOffset = -1.2f * (1f - easedP);

                for (int i = 0; i < count; i++)
                {
                    _itemsDistanceScales[i] = easedP;
                    _itemsAlpha[i] = clampedAlpha;
                    _itemsAnimScales[i] = 0.6f + 0.4f * easedP;
                }
            }

            // sequential (overlapping sleek wave)
            else if (type == RingAnimationType.Sequential)
            {
                _angleOffset = 0;
                float overlap = 0.55f;
                float window = 1f - overlap;

                for (int i = 0; i < count; i++)
                {
                    float start = count > 1 ? (i / (float)(count - 1)) * overlap : 0f;
                    float localT = Math.Clamp((rawP - start) / window, 0f, 1f);
                    float localEased = EasingHelper.Ease(localT, easing);

                    _itemsDistanceScales[i] = localEased;
                    _itemsAlpha[i] = Math.Clamp(localEased, 0f, 1f);
                    _itemsAnimScales[i] = 0.7f + 0.3f * localEased;
                }
            }

            // fade (subtle scale + eased opacity)
            else if (type == RingAnimationType.Fade)
            {
                _angleOffset = 0;
                float itemScale = 0.85f + 0.15f * easedP;

                for (int i = 0; i < count; i++)
                {
                    _itemsDistanceScales[i] = 1f;
                    _itemsAlpha[i] = clampedAlpha;
                    _itemsAnimScales[i] = itemScale;
                }
            }

            if (now > _animEndTime)
            {
                AnimationState state = _animState == AnimationState.Opening ? AnimationState.Opened : AnimationState.Closed;
                SetAnimState(state);
            }
        }

        private enum AnimationState
        {
            Opening = 0,
            Opened = 1,
            Closing = 2,
            Closed = 3
        }
        #endregion
    }
}
