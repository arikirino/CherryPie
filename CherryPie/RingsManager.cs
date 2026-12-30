using System.Collections.Generic;
using CherryPie.Helpers;
using CherryPie.Models;

namespace CherryPie
{
    public class RingsManager
    {
        private static readonly string[] _ringIds = BuildRingIds(64);

        private static string[] BuildRingIds(int count)
        {
            string[] ids = new string[count];
            for (int i = 0; i < count; i++)
            {
                ids[i] = $"ring_{i}";
            }
            return ids;
        }

        private static string GetRingId(int index) =>
            (uint)index < (uint)_ringIds.Length ? _ringIds[index] : $"ring_{index}";

        private Ring? _activeRing = null;
        private int _activeRingIndex = -1;
        private bool _skipNextClosedCheck = false;
        private readonly Stack<Ring> _parentStack = new();

        private List<Ring> Rings => Plugin.Settings.Rings;

        public bool IsRingActive => _activeRing is { IsActive: true } || (_activeRing != null && !_activeRing.IsClosed());
        public Ring? CurrentParentRing => _parentStack.Count > 0 ? _parentStack.Peek() : null;

        public void ForceRing(Ring ring, Ring? parent = null)
        {
            if (parent != null && parent != ring)
            {
                _parentStack.Push(parent);
            }
            _activeRing = ring;
            _activeRingIndex = Rings.IndexOf(ring);
            _skipNextClosedCheck = true;
        }

        public bool GoBackToParent(System.Numerics.Vector2? keepCenter, KeyBind? keybind)
        {
            if (_parentStack.Count == 0) return false;

            Ring parent = _parentStack.Pop();
            parent.SetTemporalKeybind(keybind);
            parent.SetForcedCenter(keepCenter);
            ForceRing(parent, parent: null);
            return true;
        }

        public void Update()
        {
            bool clearTmpKeyBinds = false;

            if (!_skipNextClosedCheck && _activeRing != null && _activeRing.IsClosed())
            {
                _activeRing = null;
                _activeRingIndex = -1;
                _parentStack.Clear();
                clearTmpKeyBinds = true;
            }
            _skipNextClosedCheck = false;

            if (_activeRing != null)
            {
                bool allowEscape = _activeRing.KeyBind.Toggle &&
                    (Plugin.Settings.EnableEscapeKeybind || _activeRing.LayoutMode == RingLayoutMode.Grid);

                if (allowEscape && KeyboardHelper.Instance.IsEscapePressed())
                {
                    _activeRing.CancelClose();
                }
                else
                {
                    _activeRing.Update();
                }
            }

            List<Ring> rings = Rings;
            int count = rings.Count;

            // Fast idle path: when a ring is already active and we don't need to clear temp binds,
            // we don't need to loop over every other closed ring.
            if (_activeRing != null && !clearTmpKeyBinds)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Ring ring = rings[i];
                if (clearTmpKeyBinds)
                {
                    ring.SetTemporalKeybind(null);
                }

                if (_activeRing == null)
                {
                    // Skip completely unbound, non-previewing rings without entering Ring.Update()
                    if (!ring.Previewing && ring.KeyBind.Key == 0)
                    {
                        continue;
                    }

                    if (ring.Update())
                    {
                        _activeRing = ring;
                        _activeRingIndex = i;
                        if (!clearTmpKeyBinds) break;
                    }
                }
                else if (ring != _activeRing && !ring.IsClosed())
                {
                    ring.ForceClose();
                }
            }
        }

        public void Draw()
        {
            if (_activeRing != null)
            {
                _activeRing.Draw(GetRingId(_activeRingIndex >= 0 ? _activeRingIndex : 0));
            }

            List<Ring> rings = Rings;
            for (int i = 0; i < rings.Count; i++)
            {
                if (_activeRingIndex == i) continue;
                if (!rings[i].Previewing) continue;

                rings[i].Draw(GetRingId(i));
            }
        }
    }
}
