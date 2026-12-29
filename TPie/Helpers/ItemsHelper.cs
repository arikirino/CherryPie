using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;

namespace TPie.Helpers
{
    internal readonly record struct ItemKey(uint ItemId, bool IsHq);

    internal readonly struct UsableItemMeta
    {
        public readonly string Name;
        public readonly uint ID;
        public readonly uint IconID;
        public readonly bool IsKey;

        public UsableItemMeta(string name, uint id, uint iconId, bool isKey)
        {
            Name = name;
            ID = id;
            IconID = iconId;
            IsKey = isKey;
        }
    }

    internal class ItemsHelper
    {
        private static readonly InventoryType[] _inventoryTypes =
        {
            InventoryType.Inventory1,
            InventoryType.Inventory2,
            InventoryType.Inventory3,
            InventoryType.Inventory4,
            InventoryType.KeyItems
        };

        #region Singleton
        private ItemsHelper()
        {
            _usableItems = new Dictionary<uint, UsableItemMeta>();
            ExcelSheet<Item>? itemsSheet = Plugin.DataManager.GetExcelSheet<Item>();
            if (itemsSheet != null)
            {
                foreach (Item item in itemsSheet)
                {
                    if (item.ItemAction.RowId > 0)
                    {
                        _usableItems[item.RowId] = new UsableItemMeta(item.Name.ToString(), item.RowId, item.Icon, false);
                    }
                }
            }

            _usableEventItems = new Dictionary<uint, UsableItemMeta>();
            ExcelSheet<EventItem>? eventItemsSheet = Plugin.DataManager.GetExcelSheet<EventItem>();
            if (eventItemsSheet != null)
            {
                foreach (EventItem item in eventItemsSheet)
                {
                    if (item.Action.RowId > 0)
                    {
                        _usableEventItems[item.RowId] = new UsableItemMeta(item.Name.ToString(), item.RowId, item.Icon, true);
                    }
                }
            }
        }

        public static void Initialize() { Instance = new ItemsHelper(); }

        public static ItemsHelper Instance { get; private set; } = null!;

        ~ItemsHelper()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected void Dispose(bool disposing)
        {
            if (!disposing)
            {
                return;
            }

            Instance = null!;
        }
        #endregion

        private readonly Dictionary<uint, UsableItemMeta> _usableItems;
        private readonly Dictionary<uint, UsableItemMeta> _usableEventItems;

        private readonly Dictionary<ItemKey, UsableItem> _inventoryItems = new Dictionary<ItemKey, UsableItem>(64);
        private long _lastScanTickMs = -1;

        public void EnsureFresh(long maxAgeMs = 250)
        {
            long now = Environment.TickCount64;
            if (_lastScanTickMs >= 0 && (now - _lastScanTickMs) < maxAgeMs)
            {
                return;
            }

            CalculateUsableItems();
        }

        public unsafe void CalculateUsableItems()
        {
            _lastScanTickMs = Environment.TickCount64;

            InventoryManager* manager = InventoryManager.Instance();
            if (manager == null) return;

            _inventoryItems.Clear();

            try
            {
                for (int t = 0; t < _inventoryTypes.Length; t++)
                {
                    InventoryContainer* container = manager->GetInventoryContainer(_inventoryTypes[t]);
                    if (container == null) continue;

                    for (int i = 0; i < container->Size; i++)
                    {
                        InventoryItem* item = container->GetInventorySlot(i);
                        if (item == null || item->Quantity == 0) continue;

                        uint itemId = item->ItemId;
                        bool hq = (item->Flags & InventoryItem.ItemFlags.HighQuality) != 0;
                        ItemKey key = new ItemKey(itemId, hq);

                        if (_inventoryItems.TryGetValue(key, out UsableItem? usableItem))
                        {
                            usableItem.Count += (uint)item->Quantity;
                        }
                        else if (_usableItems.TryGetValue(itemId, out UsableItemMeta itemMeta))
                        {
                            _inventoryItems.Add(key, new UsableItem(itemMeta, hq, (uint)item->Quantity));
                        }
                        else if (_usableEventItems.TryGetValue(itemId, out UsableItemMeta eventItemMeta))
                        {
                            _inventoryItems.Add(key, new UsableItem(eventItemMeta, hq, (uint)item->Quantity));
                        }
                    }
                }
            }
            catch { }
        }

        public UsableItem? GetUsableItem(uint itemId, bool hq)
        {
            if (_inventoryItems.TryGetValue(new ItemKey(itemId, hq), out UsableItem? value))
            {
                return value;
            }

            return null;
        }

        public List<UsableItem> GetUsableItems()
        {
            EnsureFresh();
            return new List<UsableItem>(_inventoryItems.Values);
        }

        public unsafe void Use(uint itemId)
        {
            AgentInventoryContext.Instance()->UseItem(itemId, (InventoryType)4);
        }
    }

    public class UsableItem
    {
        public readonly string Name;
        public readonly uint ID;
        public readonly bool IsHQ;
        public readonly uint IconID;
        public uint Count;
        public readonly bool IsKey;

        internal UsableItem(UsableItemMeta meta, bool hq, uint count)
        {
            Name = meta.Name;
            ID = meta.ID;
            IsHQ = hq;
            IconID = meta.IconID;
            Count = count;
            IsKey = meta.IsKey;
        }

        public override string ToString()
        {
            return $"UsableItem: {ID}, {Name}, {IsHQ}, {IconID}, {Count}";
        }
    }
}
