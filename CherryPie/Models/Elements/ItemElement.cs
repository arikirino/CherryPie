using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game;
using System.Numerics;
using CherryPie.Helpers;

namespace CherryPie.Models.Elements
{
    public class ItemElement : RingElement
    {
        public uint ItemID;
        public string Name;
        public bool HQ;

        public ItemElement(uint itemId, bool hq, string name, uint iconId)
        {
            ItemID = itemId;
            Name = name;
            HQ = hq;
            IconID = iconId;
        }

        public ItemElement() : this(0, false, "", 0) { }

        public override unsafe void ExecuteAction()
        {
            UsableItem? item = ItemsHelper.Instance?.GetUsableItem(ItemID, HQ);
            if (item == null || item.Count == 0) return;

            uint id = HQ ? ItemID + 1000000 : ItemID;
            ItemsHelper.Instance?.Use(id);
        }

        public override bool IsValid()
        {
            return ItemID > 0;
        }

        public override string InvalidReason()
        {
            return "Select an item.";
        }

        public override string Description()
        {
            UsableItem? item = ItemsHelper.Instance?.GetUsableItem(ItemID, HQ);

            string hqString = HQ ? " (HQ)" : "";
            string countString = item?.IsKey == true ? "" : $" x{item?.Count ?? 0}";

            return $"{Name}{hqString}{countString}";
        }

        public override bool isHQ()
        {
            return HQ;
        }

        public override void Draw(Vector2 position, Vector2 size, float scale, bool selected, uint color, float alpha, bool tooltip, ImDrawListPtr drawList)
        {
            UsableItem? item = ItemsHelper.Instance?.GetUsableItem(ItemID, HQ);
            uint count = item?.Count ?? 0;
            bool empty = item == null || count == 0;
            float drawAlpha = empty ? alpha * 0.38f : alpha;

            base.Draw(position, size, scale, selected, color, drawAlpha, tooltip, drawList);

            size = size * scale;

            // count badge (shows 0 in red when out of stock, or remaining stack count)
            if (Plugin.Settings.ShowRemainingItemCount && item?.IsKey != true)
            {
                Vector2 textPos = position + size / 2 - new Vector2(2 * scale);
                if (empty)
                {
                    uint aByte = (uint)(System.Math.Clamp(alpha, 0f, 1f) * 255f + 0.5f) << 24;
                    uint redFill = aByte | 0x005A60E0u;
                    uint blackOutline = aByte;
                    DrawHelper.DrawOutlinedText("0", textPos, true, scale, redFill, blackOutline, drawList);
                }
                else
                {
                    DrawHelper.DrawOutlinedText(DrawHelper.GetCachedIntString((int)count), textPos, true, scale, drawList, null, alpha);
                }
            }

            // cooldown
            if (!empty && Plugin.Settings.ShowCooldowns)
            {
                DrawHelper.DrawCooldown(item!.IsKey ? ActionType.EventItem : ActionType.Item, ItemID, position, size, scale, drawList, alpha);
            }
        }
    }
}
