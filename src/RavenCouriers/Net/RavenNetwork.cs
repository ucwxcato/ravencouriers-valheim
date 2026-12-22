using System;
using System.Collections.Generic;
using System.IO;
using RavenCouriers.Coop;
using RavenCouriers.Flight;
using RavenCouriers.Players;
using UnityEngine;

namespace RavenCouriers.Net
{
    internal enum RecipientDeliveryMode
    {
        Unknown = 0,
        Box = 1,
        Direct = 2,
        OfflineBox = 3,
        OfflineNoBox = 4,
        Self = 5
    }

    internal sealed class RecipientInfo
    {
        internal long PlayerId;
        internal string CharacterName;
        internal bool Online;
        internal RecipientDeliveryMode Mode;
        internal double CooldownSeconds;
    }

    internal sealed class ActiveFlightStatus
    {
        internal bool HasFlight;
        internal double DepartedAt;
        internal double OutboundDuration;
        internal double ReturnDuration;
        internal FlightStatus Status;
        internal string RecipientName = "";
        internal string ItemName = "";
    }

    internal static class RavenNetwork
    {
        private static ZRoutedRpc _registeredRpc;
        private static readonly List<RecipientInfo> Recipients = new List<RecipientInfo>();
        private static readonly HashSet<string> DirectReceipts = new HashSet<string>();
        private static long _receiptWorld;
        private static long _receiptPlayer;

        internal static void EnsureRegistered()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc == null || ReferenceEquals(rpc, _registeredRpc)) return;

            rpc.Register("RC_RequestRecipients", (Action<long>)OnRequestRecipients);
            rpc.Register<ZPackage>("RC_Recipients", OnRecipients);
            rpc.Register<ZDOID, long, int, int>("RC_RequestSend", OnRequestSend);
            rpc.Register<bool, string>("RC_SendResult", OnSendResult);
            rpc.Register<string, ZPackage>("RC_DirectDelivery", OnDirectDelivery);
            rpc.Register<string, bool, string>("RC_DirectDeliveryAck", OnDirectDeliveryAck);
            rpc.Register<string, Vector3, bool>("RC_DeliveryNotice", OnDeliveryNotice);
            rpc.Register<ZPackage>("RC_FlightVisual", OnFlightVisual);
            rpc.Register<ZDOID>("RC_RequestCoopStatus", OnRequestCoopStatus);
            rpc.Register<ZPackage>("RC_CoopStatus", OnCoopStatus);
            _registeredRpc = rpc;
            Plugin.Info("RavenCouriers routed RPCs registered.");
        }

        internal static void RequestRecipients()
        {
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC("RC_RequestRecipients");
        }

        internal static void RequestCoopStatus(ZDOID coop)
        {
            if (ZRoutedRpc.instance != null && !coop.IsNone())
            {
                ZRoutedRpc.instance.InvokeRoutedRPC("RC_RequestCoopStatus", coop);
            }
        }

        internal static void RequestSend(ZDOID coop, long recipientId, int slotX, int slotY)
        {
            if (ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC("RC_RequestSend", coop, recipientId, slotX, slotY);
        }

        internal static void RefreshKnownPlayers()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

            if (Player.m_localPlayer != null)
            {
                KnownPlayerRegistry.Seen(Player.m_localPlayer.GetPlayerID(), Player.m_localPlayer.GetPlayerName());
                KnownPlayerRegistry.Touch(Player.m_localPlayer.GetPlayerID());
            }

            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                if (!peer.IsReady() || peer.m_playerID == 0L) continue;
                KnownPlayerRegistry.Seen(peer.m_playerID, peer.m_playerName);
                KnownPlayerRegistry.Touch(peer.m_playerID);
            }
        }

        internal static bool IsOnline(long playerId) => PeerIdForPlayer(playerId) >= 0L;

        internal static long PeerIdForPlayer(long playerId)
        {
            if (ZNet.instance == null || playerId == 0L) return -1L;
            if (Player.m_localPlayer != null && Player.m_localPlayer.GetPlayerID() == playerId)
            {
                return ZNet.GetUID();
            }

            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                if (peer.IsReady() && peer.m_playerID == playerId) return peer.m_uid;
            }
            return -1L;
        }

        internal static long PlayerIdForPeer(long peerId)
        {
            if (ZNet.instance == null) return 0L;
            if (Player.m_localPlayer != null && peerId == ZNet.GetUID())
            {
                return Player.m_localPlayer.GetPlayerID();
            }

            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                if (peer.m_uid == peerId) return peer.m_playerID;
            }
            return 0L;
        }

        internal static void SendDirectDelivery(long peerId, string flightId, ZPackage itemPackage)
        {
            if (ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(peerId, "RC_DirectDelivery", flightId, itemPackage);
            }
        }

        internal static void NotifyPlayer(long playerId, string message, Vector3 effectPosition, bool showEffect)
        {
            if (ZRoutedRpc.instance == null) return;
            long peerId = PeerIdForPlayer(playerId);
            if (peerId < 0L) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(peerId, "RC_DeliveryNotice", message, effectPosition, showEffect);
        }

        private static void BroadcastFlight(FlightRecord flight, Vector3 source, Vector3 destination)
        {
            if (ZRoutedRpc.instance == null) return;
            long directRecipient = flight.Mode == FlightMode.Direct ? flight.RecipientId : 0L;
            var package = new ZPackage();
            package.Write(flight.Id);
            package.Write(source);
            package.Write(destination);
            package.Write(flight.DepartedAt);
            package.Write(flight.OutboundDuration);
            package.Write(flight.ReturnDuration);
            package.Write(directRecipient);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, "RC_FlightVisual", package);
        }

        private static void OnRequestRecipients(long senderPeerId)
        {
            if (!RequireServer()) return;
            KnownPlayerRegistry.EnsureLoaded();
            RefreshKnownPlayers();
            long requester = PlayerIdForPeer(senderPeerId);
            KnownPlayerRegistry.Seen(requester, PlayerName(requester));

            var package = new ZPackage();
            List<KnownPlayer> players = KnownPlayerRegistry.Snapshot();
            package.Write(players.Count);
            foreach (KnownPlayer player in players)
            {
                bool online = IsOnline(player.PlayerId);
                ZDO box = CoopLocator.FindPrimaryBox(player.PlayerId);
                if (box != null) KnownPlayerRegistry.SetBox(player.PlayerId, box.m_uid);

                RecipientDeliveryMode mode;
                if (player.PlayerId == requester) mode = RecipientDeliveryMode.Self;
                else if (box != null) mode = online ? RecipientDeliveryMode.Box : RecipientDeliveryMode.OfflineBox;
                else mode = online ? RecipientDeliveryMode.Direct : RecipientDeliveryMode.OfflineNoBox;

                package.Write(player.PlayerId);
                package.Write(player.CharacterName);
                package.Write(online);
                package.Write((int)mode);
                package.Write(KnownPlayerRegistry.CooldownRemainingSeconds(requester, player.PlayerId));
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(senderPeerId, "RC_Recipients", package);
        }

        private static void OnRecipients(long senderPeerId, ZPackage package)
        {
            int count = package.ReadInt();
            Recipients.Clear();
            for (int i = 0; i < count; i++)
            {
                Recipients.Add(new RecipientInfo
                {
                    PlayerId = package.ReadLong(),
                    CharacterName = package.ReadString(),
                    Online = package.ReadBool(),
                    Mode = (RecipientDeliveryMode)package.ReadInt(),
                    CooldownSeconds = package.ReadDouble()
                });
            }
            CoopPanel.OnRecipientsReceived(Recipients);
        }

        private static void OnRequestSend(long senderPeerId, ZDOID coop, long recipientId, int slotX, int slotY)
        {
            if (!RequireServer()) return;
            KnownPlayerRegistry.EnsureLoaded();
            long senderId = PlayerIdForPeer(senderPeerId);
            KnownPlayerRegistry.Seen(senderId, PlayerName(senderId));
            bool success = FlightService.TryLaunch(senderId, coop, recipientId, slotX, slotY,
                out string message, out Vector3 visualSource, out Vector3 visualDestination, out FlightRecord flight);

            ZRoutedRpc.instance.InvokeRoutedRPC(senderPeerId, "RC_SendResult", success, message);
            if (success) BroadcastFlight(flight, visualSource, visualDestination);
        }

        private static void OnSendResult(long senderPeerId, bool success, string message)
        {
            CoopPanel.OnSendResult(success, message);
        }

        private static void OnDirectDelivery(long senderPeerId, string flightId, ZPackage itemPackage)
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            bool success = TryReceiveDirect(player, flightId, itemPackage, out string reason, out bool isBook);
            if (ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC("RC_DirectDeliveryAck", flightId, success, reason);
            }

            if (success)
            {
                string noun = isBook ? "book" : "letter";
                player.Message(MessageHud.MessageType.Center, $"A raven delivered a {noun} to you.");
                ArrivalEffect.Spawn(player.transform.position + Vector3.up * 1.2f);
            }
        }

        private static bool TryReceiveDirect(Player player, string flightId, ZPackage itemPackage, out string reason, out bool isBook)
        {
            reason = "";
            isBook = false;
            LoadReceipts();
            if (DirectReceipts.Contains(flightId))
            {
                reason = "";
                return true;
            }

            var temp = new Inventory("RavenCouriersDirectReceive", null, 1, 1);
            temp.Load(new ZPackage(itemPackage.GetArray()));
            ItemDrop.ItemData item = temp.GetAllItems().Count > 0 ? temp.GetAllItems()[0] : null;
            if (item == null)
            {
                reason = "the mail data was unreadable";
                return false;
            }
            isBook = Items.BookItem.IsBook(item);
            if (!player.GetInventory().CanAddItem(item, 1))
            {
                reason = "your inventory is full";
                return false;
            }

            ItemDrop.ItemData delivered = FlightMetadata.DeliveredCopy(item, flightId);
            if (!player.GetInventory().AddItem(delivered))
            {
                reason = "your inventory is full";
                return false;
            }

            DirectReceipts.Add(flightId);
            SaveReceipts();
            return true;
        }

        private static void OnDirectDeliveryAck(long senderPeerId, string flightId, bool success, string reason)
        {
            if (!RequireServer()) return;
            FlightService.HandleDirectAck(senderPeerId, flightId, success, reason);
        }

        private static void OnDeliveryNotice(long senderPeerId, string message, Vector3 effectPosition, bool showEffect)
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;
            player.Message(MessageHud.MessageType.Center, message);
            if (showEffect) ArrivalEffect.Spawn(effectPosition);
        }

        private static void OnFlightVisual(long senderPeerId, ZPackage package)
        {
            string flightId = package.ReadString();
            Vector3 source = package.ReadVector3();
            Vector3 destination = package.ReadVector3();
            double departedAt = package.ReadDouble();
            double outbound = package.ReadDouble();
            double returnDuration = package.ReadDouble();
            long directRecipient = package.ReadLong();
            RavenVisual.Spawn(flightId, source, destination, departedAt, outbound, returnDuration, directRecipient);
        }

        private static void OnRequestCoopStatus(long senderPeerId, ZDOID coopId)
        {
            if (!RequireServer()) return;
            long requesterId = PlayerIdForPeer(senderPeerId);

            var package = new ZPackage();
            FlightRecord active = FlightService.ActiveFlightForCoop(coopId);
            if (active != null)
            {
                package.Write(true);
                package.Write(active.DepartedAt);
                package.Write(active.OutboundDuration);
                package.Write(active.ReturnDuration);
                package.Write((int)active.Status);
                string recipientName = KnownPlayerRegistry.TryGet(active.RecipientId, out KnownPlayer r)
                    ? r.CharacterName
                    : "Unknown";
                package.Write(recipientName);
                package.Write(FlightService.ActiveFlightItemName(active));
            }
            else
            {
                package.Write(false);
            }

            int maxHistory = Plugin.HistoryMaxEntries != null ? Plugin.HistoryMaxEntries.Value : 20;
            List<FlightHistoryEntry> entries = FlightHistoryStore.ForCharacter(requesterId, maxHistory);
            package.Write(entries.Count);
            foreach (FlightHistoryEntry entry in entries)
            {
                package.Write(entry.TimestampUtcTicks);
                package.Write(entry.SenderId);
                package.Write(entry.SenderName ?? "");
                package.Write(entry.RecipientId);
                package.Write(entry.RecipientName ?? "");
                package.Write(entry.ItemName ?? "");
                package.Write(entry.Status ?? "");
                package.Write(entry.Mode ?? "");
                package.Write(entry.Reason ?? "");
            }

            ZRoutedRpc.instance.InvokeRoutedRPC(senderPeerId, "RC_CoopStatus", package);
        }

        private static void OnCoopStatus(long senderPeerId, ZPackage package)
        {
            var status = new ActiveFlightStatus();
            status.HasFlight = package.ReadBool();
            if (status.HasFlight)
            {
                status.DepartedAt = package.ReadDouble();
                status.OutboundDuration = package.ReadDouble();
                status.ReturnDuration = package.ReadDouble();
                status.Status = (FlightStatus)package.ReadInt();
                status.RecipientName = package.ReadString();
                status.ItemName = package.ReadString();
            }

            int count = package.ReadInt();
            var history = new List<FlightHistoryEntry>(count);
            for (int i = 0; i < count; i++)
            {
                history.Add(new FlightHistoryEntry
                {
                    TimestampUtcTicks = package.ReadLong(),
                    SenderId = package.ReadLong(),
                    SenderName = package.ReadString(),
                    RecipientId = package.ReadLong(),
                    RecipientName = package.ReadString(),
                    ItemName = package.ReadString(),
                    Status = package.ReadString(),
                    Mode = package.ReadString(),
                    Reason = package.ReadString()
                });
            }

            CoopPanel.OnCoopStatusReceived(status, history);
        }

        private static bool RequireServer() => ZNet.instance != null && ZNet.instance.IsServer();

        private static string PlayerName(long playerId)
        {
            if (Player.m_localPlayer != null && Player.m_localPlayer.GetPlayerID() == playerId)
            {
                return Player.m_localPlayer.GetPlayerName();
            }
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                if (peer.m_playerID == playerId) return peer.m_playerName;
            }
            return KnownPlayerRegistry.TryGet(playerId, out KnownPlayer player) ? player.CharacterName : "Unknown character";
        }

        private static void LoadReceipts()
        {
            if (ZNet.instance == null || Player.m_localPlayer == null) return;
            long world = ZNet.instance.GetWorldUID();
            long player = Player.m_localPlayer.GetPlayerID();
            if (world == _receiptWorld && player == _receiptPlayer) return;

            _receiptWorld = world;
            _receiptPlayer = player;
            DirectReceipts.Clear();
            string path = ReceiptPath(world, player);
            if (!File.Exists(path)) return;
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    if (!string.IsNullOrWhiteSpace(line)) DirectReceipts.Add(line.Trim());
                }
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not read direct-delivery receipts: " + ex);
            }
        }

        private static void SaveReceipts()
        {
            if (_receiptWorld == 0L || _receiptPlayer == 0L) return;
            try
            {
                string path = ReceiptPath(_receiptWorld, _receiptPlayer);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var recent = new List<string>(DirectReceipts);
                if (recent.Count > 1000) recent.RemoveRange(0, recent.Count - 1000);
                File.WriteAllLines(path, recent);
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not save direct-delivery receipts: " + ex);
            }
        }

        private static string ReceiptPath(long world, long player) =>
            Path.Combine(BepInEx.Paths.ConfigPath, "RavenCouriers", "receipts-" + world + "-" + player + ".txt");
    }

    internal sealed class RavenRuntime : MonoBehaviour
    {
        private float _nextRefresh;

        private void Update()
        {
            RavenNetwork.EnsureRegistered();
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNet.instance.GetWorld() == null) return;

            KnownPlayerRegistry.EnsureLoaded();
            if (Time.time >= _nextRefresh)
            {
                _nextRefresh = Time.time + 2f;
                RavenNetwork.RefreshKnownPlayers();
                KnownPlayerRegistry.Save();
                CoopOwnership.EnforceOnServer();
            }

            FlightService.EnsureLoaded();
            FlightService.Tick();
        }
    }
}
