using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;

namespace CherryPie.Helpers
{
    internal readonly record struct ItemKey(uint ItemId, bool IsHq);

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
        }

        public static void Initialize() { Instance = new ItemsHelper(); }

        public static ItemsHelper Instance { get; private set; } = null!;

        public void Dispose()
        {
            Instance = null!;
        }
        #endregion

        // Lazily populated on first inventory scan — zero work at plugin startup.
        private Dictionary<uint, Item>? _usableItems;
        private Dictionary<uint, EventItem>? _usableEventItems;
        private readonly Dictionary<uint, string> _itemNameCache = new Dictionary<uint, string>(64);

        private readonly Dictionary<ItemKey, UsableItem> _inventoryItems = new Dictionary<ItemKey, UsableItem>(64);
        private long _lastScanTickMs = -1;

        private void EnsureSheetsLoaded()
        {
            if (_usableItems != null) return;

            _usableItems = new Dictionary<uint, Item>(4096);
            ExcelSheet<Item>? itemsSheet = Plugin.DataManager.GetExcelSheet<Item>();
            if (itemsSheet != null)
            {
                foreach (Item item in itemsSheet)
                {
                    if (item.ItemAction.RowId > 0)
                    {
                        _usableItems[item.RowId] = item;
                    }
                }
            }

            _usableEventItems = new Dictionary<uint, EventItem>(256);
            ExcelSheet<EventItem>? eventItemsSheet = Plugin.DataManager.GetExcelSheet<EventItem>();
            if (eventItemsSheet != null)
            {
                foreach (EventItem item in eventItemsSheet)
                {
                    if (item.Action.RowId > 0)
                    {
                        _usableEventItems[item.RowId] = item;
                    }
                }
            }
        }

        private string GetCachedItemName(Item item)
        {
            if (!_itemNameCache.TryGetValue(item.RowId, out string? name))
            {
                name = item.Name.ToString();
                _itemNameCache[item.RowId] = name;
            }
            return name;
        }

        private string GetCachedEventItemName(EventItem item)
        {
            uint key = item.RowId | 0x80000000u;
            if (!_itemNameCache.TryGetValue(key, out string? name))
            {
                name = item.Name.ToString();
                _itemNameCache[key] = name;
            }
            return name;
        }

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
            EnsureSheetsLoaded();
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
                        else if (_usableItems!.TryGetValue(itemId, out Item itemData))
                        {
                            _inventoryItems.Add(key, new UsableItem(GetCachedItemName(itemData), itemData.RowId, hq, itemData.Icon, (uint)item->Quantity, false));
                        }
                        else if (_usableEventItems!.TryGetValue(itemId, out EventItem eventItemData))
                        {
                            _inventoryItems.Add(key, new UsableItem(GetCachedEventItemName(eventItemData), eventItemData.RowId, hq, eventItemData.Icon, (uint)item->Quantity, true));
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

        internal UsableItem(string name, uint id, bool hq, uint iconId, uint count, bool isKey)
        {
            Name = name;
            ID = id;
            IsHQ = hq;
            IconID = iconId;
            Count = count;
            IsKey = isKey;
        }

        public override string ToString()
        {
            return $"UsableItem: {ID}, {Name}, {IsHQ}, {IconID}, {Count}";
        }
    }
}
