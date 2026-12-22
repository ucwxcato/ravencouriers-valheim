using System;
using System.Collections.Generic;

namespace RavenCouriers.Coop
{
    internal static class CoopLocator
    {
        private static int CoopPrefabHash => CoopPiece.PieceName.GetStableHashCode();

        internal static ZDO FindCoop(ZDOID id)
        {
            if (id.IsNone() || ZDOMan.instance == null) return null;
            ZDO zdo = ZDOMan.instance.GetZDO(id);
            return IsCoop(zdo) ? zdo : null;
        }

        internal static ZDO FindPrimaryBox(long ownerPlayerId)
        {
            if (ownerPlayerId == 0L || ZDOMan.instance == null) return null;

            ZDO best = null;
            foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
            {
                if (!IsCoop(zdo) || zdo.GetLong(ZDOVars.s_creator, 0L) != ownerPlayerId) continue;
                if (best == null || CompareCoops(zdo, best) < 0) best = zdo;
            }
            return best;
        }

        internal static bool IsCoop(ZDO zdo) =>
            zdo != null && zdo.IsValid() && zdo.GetPrefab() == CoopPrefabHash;

        internal static List<ZDO> AllCoops()
        {
            var result = new List<ZDO>();
            if (ZDOMan.instance == null) return result;
            foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
            {
                if (IsCoop(zdo)) result.Add(zdo);
            }
            return result;
        }

        internal static int CompareCoops(ZDO a, ZDO b)
        {
            int byUser = a.m_uid.UserID.CompareTo(b.m_uid.UserID);
            return byUser != 0 ? byUser : a.m_uid.ID.CompareTo(b.m_uid.ID);
        }
    }

    // Server-side access to a coop's one Container. Loaded coops use the live inventory;
    // offline/unloaded coops are read from the same ZDO byte array Container.Save writes.
    internal sealed class CoopInventoryAccess
    {
        internal ZDO Zdo { get; private set; }
        internal Inventory Inventory { get; private set; }

        private CoopInventoryAccess(ZDO zdo, Inventory inventory)
        {
            Zdo = zdo;
            Inventory = inventory;
        }

        internal static CoopInventoryAccess Load(ZDO zdo)
        {
            if (zdo == null) return null;

            byte[] bytes = zdo.GetByteArray(ZDOVars.s_items);
            if (bytes != null && bytes.Length > 0)
            {
                var stored = new Inventory("Raven Coop", null, CoopLayout.ColumnCount, CoopLayout.RowCount);
                stored.Load(new ZPackage(bytes));
                return new CoopInventoryAccess(zdo, stored);
            }

            // Before the first save there is no byte array. Fall back to the live inventory
            // only in that case; reading a stale, not-yet-loaded live container after a save
            // could otherwise overwrite real items with an empty inventory.
            Inventory live = null;
            if (ZNetScene.instance != null)
            {
                ZNetView view = ZNetScene.instance.FindInstance(zdo);
                Container container = view != null ? view.GetComponent<Container>() : null;
                if (container != null) live = container.GetInventory();
            }
            if (live != null) return new CoopInventoryAccess(zdo, live);

            return new CoopInventoryAccess(zdo,
                new Inventory("Raven Coop", null, CoopLayout.ColumnCount, CoopLayout.RowCount));
        }

        internal void Save()
        {
            if (Zdo == null || Inventory == null) return;
            var package = new ZPackage();
            Inventory.Save(package);
            Zdo.Set(ZDOVars.s_items, package.GetArray());
        }

        internal int CountItemsInRange(SlotRange range)
        {
            if (Inventory == null) return 0;
            int count = 0;
            for (int i = range.Start; i < range.End; i++)
            {
                if (ItemAt(i) != null) count++;
            }
            return count;
        }

        internal void SyncUnreadCount(int inboxSlots)
        {
            if (Zdo == null || Inventory == null) return;
            int count = CountItemsInRange(CoopLayout.Inbox(inboxSlots));
            if (Zdo.GetInt(RavenCoop.UnreadCountKey, -1) != count)
            {
                Zdo.Set(RavenCoop.UnreadCountKey, count);
            }
        }

        internal ItemDrop.ItemData ItemAt(int slotIndex)
        {
            Vector2i slot = SlotAt(slotIndex);
            return Inventory.GetItemAt(slot.x, slot.y);
        }

        internal ItemDrop.ItemData ItemAt(Vector2i slot) => Inventory.GetItemAt(slot.x, slot.y);

        internal static Vector2i SlotAt(int index) =>
            new Vector2i(index % CoopLayout.ColumnCount, index / CoopLayout.ColumnCount);

        internal static int IndexAt(Vector2i slot) => slot.x + slot.y * CoopLayout.ColumnCount;

        internal ItemDrop.ItemData TakeOne(int slotIndex)
        {
            ItemDrop.ItemData item = ItemAt(slotIndex);
            if (item == null) return null;

            if (item.m_stack > 1)
            {
                ItemDrop.ItemData one = item.Clone();
                one.m_stack = 1;
                item.m_stack -= 1;
                return one;
            }

            Inventory.GetAllItems().Remove(item);
            item.m_gridPos = new Vector2i(-1, -1);
            return item;
        }

        internal bool PutInSlot(ItemDrop.ItemData item, int slotIndex)
        {
            if (item == null || slotIndex < 0 || slotIndex >= CoopLayout.TotalSlots) return false;
            Vector2i slot = SlotAt(slotIndex);
            if (Inventory.GetItemAt(slot.x, slot.y) != null) return false;

            item.m_gridPos = slot;
            Inventory.GetAllItems().Add(item);
            return true;
        }

        internal bool RemoveOneAt(int slotIndex)
        {
            ItemDrop.ItemData item = ItemAt(slotIndex);
            if (item == null) return false;

            if (item.m_stack > 1)
            {
                item.m_stack -= 1;
                return true;
            }

            return Inventory.GetAllItems().Remove(item);
        }

        internal int FindFreeSlot(SlotRange range)
        {
            for (int i = range.Start; i < range.End; i++)
            {
                if (ItemAt(i) == null) return i;
            }
            return -1;
        }

        internal int FindStackSlot(SlotRange range, ItemDrop.ItemData incoming)
        {
            for (int i = range.Start; i < range.End; i++)
            {
                ItemDrop.ItemData existing = ItemAt(i);
                if (existing == null || existing.m_shared == null || incoming.m_shared == null) continue;
                if (!existing.IsSameType(incoming)) continue;
                if (existing.m_stack < existing.m_shared.m_maxStackSize) return i;
            }
            return -1;
        }

        internal bool AddOneToRange(SlotRange range, ItemDrop.ItemData item)
        {
            int stackSlot = FindStackSlot(range, item);
            if (stackSlot >= 0)
            {
                ItemDrop.ItemData existing = ItemAt(stackSlot);
                existing.m_stack += item.m_stack;
                return true;
            }

            int free = FindFreeSlot(range);
            return free >= 0 && PutInSlot(item, free);
        }

        internal bool HasItemIn(SlotRange range) => FirstItemIn(range) != null;

        internal ItemDrop.ItemData FirstItemIn(SlotRange range)
        {
            for (int i = range.Start; i < range.End; i++)
            {
                ItemDrop.ItemData item = ItemAt(i);
                if (item != null) return item;
            }
            return null;
        }
    }
}