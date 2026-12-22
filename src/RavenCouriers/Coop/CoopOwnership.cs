using System;
using System.Collections.Generic;
using HarmonyLib;
using RavenCouriers.Flight;
using RavenCouriers.Net;
using RavenCouriers.Players;
using UnityEngine;

namespace RavenCouriers.Coop
{
    // One coop and its one raven per character. The client check prevents the normal
    // accidental second placement; the server check is the authority and also cleans
    // up duplicates left by older builds.
    internal static class CoopOwnership
    {
        internal static void EnforceOnServer()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNet.instance.GetWorld() == null) return;
            KnownPlayerRegistry.EnsureLoaded();

            var byOwner = new Dictionary<long, List<ZDO>>();
            foreach (ZDO coop in CoopLocator.AllCoops())
            {
                long owner = coop.GetLong(ZDOVars.s_creator, 0L);
                if (owner == 0L) continue;
                if (!byOwner.TryGetValue(owner, out List<ZDO> coops)) byOwner[owner] = coops = new List<ZDO>();
                coops.Add(coop);
            }

            foreach (KeyValuePair<long, List<ZDO>> pair in byOwner)
            {
                long owner = pair.Key;
                List<ZDO> coops = pair.Value;
                coops.Sort(CoopLocator.CompareCoops);

                ZDO keep = CoopLocator.FindCoop(KnownPlayerRegistry.GetBox(owner));
                if (keep == null || !coops.Contains(keep)) keep = coops[0];
                KnownPlayerRegistry.SetBox(owner, keep.m_uid);

                foreach (ZDO coop in coops)
                {
                    if (coop == keep) continue;
                    if (HasFlightPayload(coop)) continue;
                    RemoveExtraCoop(coop, owner);
                }
            }
        }

        private static bool HasFlightPayload(ZDO coop)
        {
            CoopInventoryAccess access = CoopInventoryAccess.Load(coop);
            if (access == null) return false;
            SlotRange range = CoopLayout.Flight(Plugin.InboxSlots.Value);
            for (int i = range.Start; i < range.End; i++)
            {
                ItemDrop.ItemData item = access.ItemAt(i);
                if (item != null && !string.IsNullOrEmpty(FlightMetadata.FlightId(item))) return true;
            }
            return false;
        }

        private static void RemoveExtraCoop(ZDO coop, long owner)
        {
            Vector3 position = coop.GetPosition();
            DropContents(coop, position);
            DropWoodRefund(position);

            ZNetView view = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(coop) : null;
            if (view != null) ZNetScene.instance.Destroy(view.gameObject);
            else ZDOMan.instance.DestroyZDO(coop);

            RavenNetwork.NotifyPlayer(owner,
                "Only one raven coop is allowed per character. The extra coop was removed and its contents dropped.",
                position + Vector3.up, false);
            Plugin.Info($"Removed extra coop {coop.m_uid} for character {owner}; kept one coop.");
        }

        private static void DropContents(ZDO coop, Vector3 position)
        {
            CoopInventoryAccess access = CoopInventoryAccess.Load(coop);
            if (access == null) return;
            var items = new List<ItemDrop.ItemData>(access.Inventory.GetAllItems());
            int dropped = 0;
            foreach (ItemDrop.ItemData item in items)
            {
                if (item == null) continue;
                if (item.m_dropPrefab == null && ObjectDB.instance != null)
                {
                    item.m_dropPrefab = ObjectDB.instance.GetItemPrefab(item.m_shared.m_name);
                }
                if (item.m_dropPrefab == null) continue;
                ItemDrop.DropItem(item, item.m_stack, position + Vector3.up * 1.2f, Quaternion.identity);
                dropped++;
            }
            Plugin.Info($"Dropped {dropped} item stack(s) from extra coop {coop.m_uid}.");
        }

        private static void DropWoodRefund(Vector3 position)
        {
            if (ObjectDB.instance == null) return;
            GameObject prefab = ObjectDB.instance.GetItemPrefab("Wood");
            ItemDrop wood = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (wood != null) ItemDrop.DropItem(wood.m_itemData, 10, position + Vector3.up * 1.4f, Quaternion.identity);
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.TryPlacePiece))]
    internal static class SingleCoopPlacementPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Player __instance, Piece piece)
        {
            if (__instance != Player.m_localPlayer || piece == null) return true;
            if (piece.GetComponent<RavenCoop>() == null) return true;

            long playerId = __instance.GetPlayerID();
            foreach (RavenCoop coop in UnityEngine.Object.FindObjectsOfType<RavenCoop>())
            {
                ZNetView view = coop.GetComponent<ZNetView>();
                if (view == null || !view.IsValid()) continue;
                if (view.GetZDO().GetLong(ZDOVars.s_creator, 0L) != playerId) continue;

                __instance.Message(MessageHud.MessageType.Center, "You can only have one raven coop.");
                return false;
            }
            return true;
        }
    }
}
