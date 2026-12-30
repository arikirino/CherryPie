using System;
using Dalamud.Plugin.Ipc;

namespace CherryPie.Ipc
{
    internal sealed class CherryPieIpcProvider : IDisposable
    {
        private const string IsRingActiveName = "CherryPie.IsRingActive";

        private readonly ICallGateProvider<bool> _isRingActiveProvider;

        public CherryPieIpcProvider()
        {
            _isRingActiveProvider = Plugin.PluginInterface.GetIpcProvider<bool>(IsRingActiveName);
            _isRingActiveProvider.RegisterFunc(IsRingActive);
        }

        public void Dispose()
        {
            _isRingActiveProvider.UnregisterFunc();
        }

        private static bool IsRingActive() => Plugin.RingsManager is { IsRingActive: true };
    }
}
