using FFXIVClientStructs.FFXIV.Client.Game;
using System;

namespace CherryPie.Helpers
{
    internal readonly struct CooldownInfo
    {
        public readonly float Elapsed;
        public readonly float Total;
        public readonly int Charges;
        public readonly ushort MaxCharges;

        public bool IsOnCooldown => Total > 0f && Elapsed > 0f && Elapsed < Total;

        public CooldownInfo(float elapsed, float total, int charges, ushort maxCharges)
        {
            Elapsed = elapsed;
            Total = total;
            Charges = charges;
            MaxCharges = maxCharges;
        }
    }

    internal static unsafe class CooldownHelper
    {
        public static uint GetSpellActionId(uint actionId) => ActionManager.Instance()->GetAdjustedActionId(actionId);

        public static ushort GetMaxCharges(uint actionId) =>
            Plugin.ObjectTable.LocalPlayer == null
                ? (ushort)1
                : Math.Max((ushort)1, ActionManager.GetMaxCharges(actionId, Plugin.ObjectTable.LocalPlayer.Level));

        public static CooldownInfo GetCooldownInfo(ActionType type, uint actionId)
        {
            ActionManager* am = ActionManager.Instance();
            if (am == null) return default;

            uint adjustedId = type == ActionType.Action ? am->GetAdjustedActionId(actionId) : actionId;
            float rawTotal = am->GetRecastTime(type, adjustedId);
            float rawElapsed = am->GetRecastTimeElapsed(type, adjustedId);

            if (type != ActionType.Action)
            {
                return new CooldownInfo(rawElapsed, rawTotal, rawElapsed == 0f ? 1 : 0, 1);
            }

            ushort maxCharges = GetMaxCharges(adjustedId);
            if (maxCharges <= 1)
            {
                return new CooldownInfo(rawElapsed, rawTotal, rawElapsed == 0f ? 1 : 0, 1);
            }

            float perChargeTotal = rawTotal / maxCharges;
            int charges = perChargeTotal <= 0f ? maxCharges : (rawElapsed <= 0f ? maxCharges : (int)(rawElapsed / perChargeTotal));
            float chargeElapsed = rawElapsed;
            if (chargeElapsed > perChargeTotal && perChargeTotal > 0f)
            {
                chargeElapsed %= perChargeTotal;
            }

            return new CooldownInfo(chargeElapsed, perChargeTotal, charges, maxCharges);
        }
    }
}
