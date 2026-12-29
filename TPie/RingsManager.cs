using Dalamud.Logging;
using System.Collections.Generic;
using TPie.Config;
using TPie.Helpers;
using TPie.Models;

namespace TPie
{
    public class RingsManager
    {
        private Ring? _activeRing = null;
        private int _activeRingIndex = 0;
        private bool _skipNextClosedCheck = false;

        private List<Ring> Rings => Plugin.Settings.Rings;

        public bool IsRingActive => _activeRing is { IsActive: true } || _activeRing?.IsClosed() == false;

        public void ForceRing(Ring ring)
        {
            _activeRing = ring;
            _skipNextClosedCheck = true;
        }

        public void Update()
        {
            bool clearTmpKeyBinds = false;

            if (!_skipNextClosedCheck && _activeRing?.IsClosed() == true)
            {
                _activeRing = null;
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

            for (int i = 0; i < Rings.Count; i++)
            {
                if (clearTmpKeyBinds)
                {
                    Rings[i].SetTemporalKeybind(null);
                }

                if (_activeRing == null && Rings[i].Update())
                {
                    _activeRing = Rings[i];
                    _activeRingIndex = i;
                    break;
                }
                else if (Rings[i] != _activeRing)
                {
                    Rings[i].ForceClose();
                }
            }
        }

        public void Draw()
        {
            _activeRing?.Draw($"ring_{_activeRingIndex}");

            for (int i = 0; i < Rings.Count; i++)
            {
                if (_activeRingIndex == i) continue;
                if (!Rings[i].Previewing) continue;

                Rings[i].Draw($"ring_{i}");
            }
        }
    }
}
