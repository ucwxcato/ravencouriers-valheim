using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using RavenCouriers.Coop;
using RavenCouriers.Items;
using RavenCouriers.Net;
using RavenCouriers.Players;
using UnityEngine;

namespace RavenCouriers.Flight
{
    internal enum FlightMode
    {
        Box = 0,
        Direct = 1
    }

    internal enum FlightStatus
    {
        Outbound = 0,
        Returning = 1,
        DeliveredReturning = 2
    }

    internal sealed class FlightRecord
    {
        internal string Id;
        internal long SenderId;
        internal long RecipientId;
        internal ZDOID SourceCoop;
        internal ZDOID DestinationBox;
        internal FlightMode Mode;
        internal double DepartedAt;
        internal double OutboundDuration;
        internal double ReturnDuration;
        internal FlightStatus Status;
        internal string Reason = "";
        internal double NextDirectAttempt;
        internal double DeliveryAttemptStartedAt;
        internal bool ReturnNoticeSent;
    }

    internal static class FlightMetadata
    {
        private const string Prefix = "rc_f_";
        internal const string ReceiptKey = "rc_flight_receipt";
        private const string IdKey = Prefix + "id";
        private const string SenderKey = Prefix + "sender";
        private const string RecipientKey = Prefix + "recipient";
        private const string SourceKey = Prefix + "source";
        private const string BoxKey = Prefix + "box";
        private const string ModeKey = Prefix + "mode";
        private const string DepartedKey = Prefix + "departed";
        private const string DurationKey = Prefix + "duration";
        private const string ReturnDurationKey = Prefix + "return_duration";
        private const string StatusKey = Prefix + "status";
        private const string ReasonKey = Prefix + "reason";

        internal static void Apply(ItemDrop.ItemData item, FlightRecord record)
        {
            Dictionary<string, string> data = Copy(item);
            data[IdKey] = record.Id;
            data[SenderKey] = record.SenderId.ToString(CultureInfo.InvariantCulture);
            data[RecipientKey] = record.RecipientId.ToString(CultureInfo.InvariantCulture);
            data[SourceKey] = FormatZdo(record.SourceCoop);
            data[BoxKey] = FormatZdo(record.DestinationBox);
            data[ModeKey] = ((int)record.Mode).ToString(CultureInfo.InvariantCulture);
            data[DepartedKey] = record.DepartedAt.ToString("R", CultureInfo.InvariantCulture);
            data[DurationKey] = record.OutboundDuration.ToString("R", CultureInfo.InvariantCulture);
            data[ReturnDurationKey] = record.ReturnDuration.ToString("R", CultureInfo.InvariantCulture);
            data[StatusKey] = ((int)record.Status).ToString(CultureInfo.InvariantCulture);
            data[ReasonKey] = record.Reason ?? "";
            item.m_customData = data;
        }

        internal static bool TryRead(ItemDrop.ItemData item, ZDOID sourceCoop, out FlightRecord record)
        {
            record = null;
            if (item?.m_customData == null) return false;
            if (!item.m_customData.TryGetValue(IdKey, out string id) || string.IsNullOrEmpty(id)) return false;

            long sender = ReadLong(item, SenderKey);
            long recipient = ReadLong(item, RecipientKey);
            double departed = ReadDouble(item, DepartedKey);
            double outbound = ReadDouble(item, DurationKey);
            double returnDuration = ReadDouble(item, ReturnDurationKey);
            if (returnDuration <= 0d) returnDuration = outbound;
            if (recipient == 0L || !(outbound > 0d) || !(returnDuration > 0d)) return false;

            record = new FlightRecord
            {
                Id = id,
                SenderId = sender,
                RecipientId = recipient,
                SourceCoop = ParseZdo(ReadString(item, SourceKey), sourceCoop),
                DestinationBox = ParseZdo(ReadString(item, BoxKey), ZDOID.None),
                Mode = (FlightMode)ReadInt(item, ModeKey),
                DepartedAt = departed,
                OutboundDuration = outbound,
                ReturnDuration = returnDuration,
                Status = (FlightStatus)ReadInt(item, StatusKey),
                Reason = ReadString(item, ReasonKey)
            };
            if (!Enum.IsDefined(typeof(FlightMode), record.Mode)) record.Mode = FlightMode.Box;
            if (!Enum.IsDefined(typeof(FlightStatus), record.Status)) record.Status = FlightStatus.Outbound;
            return true;
        }

        internal static string FlightId(ItemDrop.ItemData item) =>
            item?.m_customData != null && item.m_customData.TryGetValue(IdKey, out string id) ? id : "";

        internal static string ReceiptId(ItemDrop.ItemData item) =>
            item?.m_customData != null && item.m_customData.TryGetValue(ReceiptKey, out string id) ? id : "";

        internal static ItemDrop.ItemData DeliveredCopy(ItemDrop.ItemData item, string flightId)
        {
            ItemDrop.ItemData copy = item.Clone();
            Dictionary<string, string> data = Copy(copy);
            RemoveFlightKeys(data);
            data[ReceiptKey] = flightId;
            copy.m_customData = data;
            copy.m_stack = 1;
            copy.m_gridPos = new Vector2i(-1, -1);
            return copy;
        }

        internal static void StripForReturn(ItemDrop.ItemData item)
        {
            Dictionary<string, string> data = Copy(item);
            RemoveFlightKeys(data);
            item.m_customData = data;
        }

        private static void RemoveFlightKeys(Dictionary<string, string> data)
        {
            var remove = new List<string>();
            foreach (string key in data.Keys)
            {
                if (key.StartsWith(Prefix, StringComparison.Ordinal)) remove.Add(key);
            }
            foreach (string key in remove) data.Remove(key);
        }

        private static Dictionary<string, string> Copy(ItemDrop.ItemData item) =>
            item.m_customData != null
                ? new Dictionary<string, string>(item.m_customData)
                : new Dictionary<string, string>();

        private static string ReadString(ItemDrop.ItemData item, string key) =>
            item.m_customData.TryGetValue(key, out string value) ? value ?? "" : "";

        private static long ReadLong(ItemDrop.ItemData item, string key) =>
            long.TryParse(ReadString(item, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) ? value : 0L;

        private static int ReadInt(ItemDrop.ItemData item, string key) =>
            int.TryParse(ReadString(item, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;

        private static double ReadDouble(ItemDrop.ItemData item, string key) =>
            double.TryParse(ReadString(item, key), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double value) ? value : 0d;

        internal static string FormatZdo(ZDOID id) =>
            id.UserID.ToString(CultureInfo.InvariantCulture) + ":" + id.ID.ToString(CultureInfo.InvariantCulture);

        private static ZDOID ParseZdo(string value, ZDOID fallback)
        {
            if (string.IsNullOrEmpty(value)) return fallback;
            int split = value.IndexOf(':');
            if (split <= 0) return fallback;
            return long.TryParse(value.Substring(0, split), NumberStyles.Integer, CultureInfo.InvariantCulture, out long user)
                && uint.TryParse(value.Substring(split + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id)
                ? new ZDOID(user, id)
                : fallback;
        }
    }

    internal static class FlightService
    {
        private const string Header = "RavenCouriersFlights2";
        private static readonly List<FlightRecord> Flights = new List<FlightRecord>();
        private static long _worldUid;
        private static float _nextTick;

        internal static void EnsureLoaded()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNet.instance.GetWorld() == null) return;
            if (ZDOMan.instance == null || ObjectDB.instance == null) return;
            long worldUid = ZNet.instance.GetWorldUID();
            if (worldUid == 0L || worldUid == _worldUid) return;

            Reset();
            _worldUid = worldUid;
            Load(FlightsPath(worldUid));
            FlightHistoryStore.EnsureLoaded();
            RebuildFromWorld();
        }

        internal static void Reset()
        {
            Flights.Clear();
            _worldUid = 0L;
            _nextTick = 0f;
            FlightHistoryStore.Reset();
        }

        internal static void Tick()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            EnsureLoaded();
            if (_worldUid == 0L || Time.time < _nextTick) return;

            _nextTick = Time.time + Math.Max(1f, Plugin.DeliveryCheckSeconds.Value);
            double now = ZNet.instance.GetTimeSeconds();
            bool changed = false;

            foreach (FlightRecord flight in new List<FlightRecord>(Flights))
            {
                if (flight.Status == FlightStatus.Outbound && now >= FlightRules.ArrivalTime(flight.DepartedAt, flight.OutboundDuration))
                {
                    TryDeliver(flight, now);
                    changed = true;
                }
                else if (flight.Status == FlightStatus.Returning && now >= FlightRules.ReturnTime(flight.DepartedAt, flight.OutboundDuration, flight.ReturnDuration))
                {
                    ReturnToOutbox(flight);
                    changed = true;
                }
                else if (flight.Status == FlightStatus.DeliveredReturning && now >= FlightRules.ReturnTime(flight.DepartedAt, flight.OutboundDuration, flight.ReturnDuration))
                {
                    RavenNetwork.NotifyPlayer(flight.SenderId, "Your raven returned to its nest.", SourcePosition(flight), false);
                    SetRavenAway(flight, false);
                    Flights.Remove(flight);
                    changed = true;
                }
            }

            if (changed) Save();
        }

        internal static bool TryLaunch(long senderId, ZDOID sourceCoopId, long recipientId, int slotX, int slotY,
            out string message, out Vector3 visualSource, out Vector3 visualDestination, out FlightRecord launched)
        {
            visualSource = Vector3.zero;
            visualDestination = Vector3.zero;
            launched = null;

            if (senderId == 0L || !KnownPlayerRegistry.TryGet(senderId, out _))
            {
                message = "Your character is not registered with the server yet.";
                return false;
            }
            if (recipientId == 0L || !KnownPlayerRegistry.TryGet(recipientId, out KnownPlayer recipient))
            {
                message = "That character is not known in this world.";
                return false;
            }
            if (!Plugin.AllowSelfSend.Value && senderId == recipientId)
            {
                message = "You cannot send mail to the same character.";
                return false;
            }

            double cooldown = KnownPlayerRegistry.CooldownRemainingSeconds(senderId, recipientId);
            if (cooldown > 0d)
            {
                message = $"That recipient is on cooldown for {Math.Ceiling(cooldown)} more seconds.";
                return false;
            }

            ZDO sourceCoop = CoopLocator.FindCoop(sourceCoopId);
            if (sourceCoop == null)
            {
                message = "The sending coop no longer exists.";
                return false;
            }
            if (sourceCoop.GetLong(ZDOVars.s_creator, 0L) != senderId)
            {
                message = "Only the character who built this coop can send from it.";
                return false;
            }
            if (HasActiveFlight(sourceCoopId))
            {
                message = "This coop's raven is already flying.";
                return false;
            }

            int slotIndex = slotX + slotY * CoopLayout.ColumnCount;
            if (slotX < 0 || slotX >= CoopLayout.ColumnCount || !CoopLayout.Outbox.Contains(slotIndex))
            {
                message = "Select an item in the outbox.";
                return false;
            }

            CoopInventoryAccess source = CoopInventoryAccess.Load(sourceCoop);
            ItemDrop.ItemData outboxItem = source.ItemAt(slotIndex);
            if (outboxItem == null)
            {
                message = "The outbox is empty.";
                return false;
            }
            if (LetterItem.IsLetter(outboxItem) && !LetterItem.CanSend(outboxItem))
            {
                message = "Seal the letter before sending it.";
                return false;
            }
            if (BookItem.IsBook(outboxItem) && !BookItem.CanSend(outboxItem))
            {
                message = "Bind the book before sending it.";
                return false;
            }

            bool recipientOnline = RavenNetwork.IsOnline(recipientId);
            ZDO box = CoopLocator.FindPrimaryBox(recipientId);
            if (box != null)
            {
                KnownPlayerRegistry.SetBox(recipientId, box.m_uid);
            }
            else if (!recipientOnline)
            {
                message = recipient.CharacterName + " is offline and has no raven box.";
                return false;
            }

            int flightSlot = source.FindFreeSlot(CoopLayout.Flight(Plugin.InboxSlots.Value));
            if (flightSlot < 0)
            {
                message = "The coop has no free flight slot.";
                return false;
            }

            double now = ZNet.instance.GetTimeSeconds();
            var record = new FlightRecord
            {
                Id = Guid.NewGuid().ToString("N"),
                SenderId = senderId,
                RecipientId = recipientId,
                SourceCoop = sourceCoopId,
                DestinationBox = box != null ? box.m_uid : ZDOID.None,
                Mode = box != null ? FlightMode.Box : FlightMode.Direct,
                DepartedAt = now,
                OutboundDuration = Plugin.SecondsToRecipient.Value,
                ReturnDuration = Plugin.SecondsToReturn.Value,
                Status = FlightStatus.Outbound
            };

            ItemDrop.ItemData payload = source.TakeOne(slotIndex);
            if (payload == null)
            {
                message = "Could not take one item from the outbox.";
                return false;
            }
            payload.m_stack = 1;
            payload.m_gridPos = new Vector2i(-1, -1);
            FlightMetadata.Apply(payload, record);

            if (!source.PutInSlot(payload, flightSlot))
            {
                // Restore the exact one-unit state if a concurrent change occupied the flight slot.
                if (outboxItem.m_stack > 0 && source.ItemAt(slotIndex) == outboxItem)
                {
                    outboxItem.m_stack += 1;
                }
                else
                {
                    FlightMetadata.StripForReturn(payload);
                    source.PutInSlot(payload, slotIndex);
                }
                source.Save();
                message = "Could not place the item in the flight slot.";
                return false;
            }
            source.Save();
            sourceCoop.Set(RavenCoop.RavenAwayKey, true);

            Flights.Add(record);
            KnownPlayerRegistry.StartCooldown(senderId, recipientId, Plugin.SendCooldownSeconds.Value);
            Save();

            visualSource = sourceCoop.GetPosition() + Vector3.up * 1.5f;
            visualDestination = box != null ? box.GetPosition() + Vector3.up * 1.5f : PlayerPosition(recipientId, visualSource);
            launched = record;
            message = "A raven took flight carrying one " + ItemName(payload) + ".";
            return true;
        }

        internal static bool HasActiveFlight(ZDOID sourceCoop)
        {
            return ActiveFlightForCoop(sourceCoop) != null;
        }

        internal static FlightRecord ActiveFlightForCoop(ZDOID sourceCoop)
        {
            foreach (FlightRecord flight in Flights)
            {
                if (flight.SourceCoop == sourceCoop) return flight;
            }
            return null;
        }

        internal static string ActiveFlightItemName(FlightRecord flight)
        {
            if (flight == null) return "";
            LocatedItem located = FindFlightItem(flight);
            return located != null ? ItemName(located.Item) : "Mail";
        }

        private static void TryDeliver(FlightRecord flight, double now)
        {
            if (flight.Mode == FlightMode.Direct)
            {
                long peerId = RavenNetwork.PeerIdForPlayer(flight.RecipientId);
                if (peerId < 0L)
                {
                    if (flight.DeliveryAttemptStartedAt <= 0d) flight.DeliveryAttemptStartedAt = now;
                    if (now - flight.DeliveryAttemptStartedAt < 60d) return;
                    MarkReturning(flight, "the recipient went offline");
                    return;
                }
                if (now < flight.NextDirectAttempt) return;
                flight.NextDirectAttempt = now + Math.Max(1d, Plugin.DeliveryCheckSeconds.Value);

                LocatedItem located = FindFlightItem(flight);
                if (located == null)
                {
                    MarkReturning(flight, "the payload is missing");
                    return;
                }

                ZPackage package = SerializeItem(located.Item);
                RavenNetwork.SendDirectDelivery(peerId, flight.Id, package);
                return;
            }

            ZDO box = CoopLocator.FindCoop(flight.DestinationBox);
            if (box == null)
            {
                MarkReturning(flight, "the recipient's box is gone");
                return;
            }

            LocatedItem sourceItem = FindFlightItem(flight);
            if (sourceItem == null)
            {
                MarkReturning(flight, "the payload is missing");
                return;
            }

            CoopInventoryAccess destination = CoopInventoryAccess.Load(box);
            ItemDrop.ItemData delivered = FlightMetadata.DeliveredCopy(sourceItem.Item, flight.Id);
            if (!destination.AddOneToRange(CoopLayout.Inbox(Plugin.InboxSlots.Value), delivered))
            {
                MarkReturning(flight, "the recipient's inbox is full");
                return;
            }
            destination.Save();
            destination.SyncUnreadCount(Plugin.InboxSlots.Value);

            string deliveredItemName = ItemName(sourceItem.Item);

            // The receipt is now persisted in the destination. A restart between these saves
            // removes the source copy instead of delivering twice.
            RemoveSourceItem(sourceItem);
            flight.Status = FlightStatus.DeliveredReturning;
            Save();
            RecordHistory(flight, deliveredItemName, "Delivered", "");

            if (RavenNetwork.IsOnline(flight.RecipientId))
            {
                string noun = BookItem.IsBook(sourceItem.Item) ? "book" : "letter";
                RavenNetwork.NotifyPlayer(flight.RecipientId, $"You received a {noun} in the mail.",
                    box.GetPosition() + Vector3.up * 1.2f, true);
            }
            KnownPlayerRegistry.SetBox(flight.RecipientId, box.m_uid);
        }

        internal static void HandleDirectAck(long senderPeerId, string flightId, bool success, string reason)
        {
            long senderId = RavenNetwork.PlayerIdForPeer(senderPeerId);
            FlightRecord flight = Flights.Find(f => f.Id == flightId);
            if (flight == null || flight.Mode != FlightMode.Direct || flight.RecipientId != senderId) return;
            if (flight.Status != FlightStatus.Outbound && flight.Status != FlightStatus.Returning) return;

            LocatedItem sourceItem = FindFlightItem(flight);
            if (success)
            {
                string deliveredItemName = sourceItem != null ? ItemName(sourceItem.Item) : "Mail";
                if (sourceItem != null) RemoveSourceItem(sourceItem);
                else if (flight.Status == FlightStatus.Returning) return;
                flight.Status = FlightStatus.DeliveredReturning;
                Save();
                RecordHistory(flight, deliveredItemName, "Delivered", "");
                Plugin.Info($"Direct delivery {flight.Id} acknowledged by {senderId}.");
            }
            else if (flight.Status == FlightStatus.Outbound)
            {
                MarkReturning(flight, string.IsNullOrEmpty(reason) ? "the recipient could not accept it" : reason);
            }
        }

        private static void MarkReturning(FlightRecord flight, string reason)
        {
            if (flight.Status == FlightStatus.Returning) return;
            flight.Status = FlightStatus.Returning;
            flight.Reason = reason ?? "delivery failed";

            LocatedItem located = FindFlightItem(flight);
            if (located != null)
            {
                FlightMetadata.Apply(located.Item, flight);
                located.Access.Save();
            }
            Save();

            string recipientName = KnownPlayerRegistry.TryGet(flight.RecipientId, out KnownPlayer player)
                ? player.CharacterName
                : "that character";
            RavenNetwork.NotifyPlayer(flight.SenderId,
                $"Delivery to {recipientName} failed: {flight.Reason}. The raven is returning.",
                SourcePosition(flight), false);
        }

        private static void ReturnToOutbox(FlightRecord flight)
        {
            LocatedItem located = FindFlightItem(flight);
            string returnedItemName = located != null ? ItemName(located.Item) : "Mail";
            if (located != null)
            {
                CoopInventoryAccess source = located.Access;
                source.Inventory.GetAllItems().Remove(located.Item);
                FlightMetadata.StripForReturn(located.Item);
                if (!source.AddOneToRange(CoopLayout.Outbox, located.Item))
                {
                    source.PutInSlot(located.Item, located.Slot);
                    FlightMetadata.Apply(located.Item, flight);
                    source.Save();
                    if (!flight.ReturnNoticeSent)
                    {
                        flight.ReturnNoticeSent = true;
                        RavenNetwork.NotifyPlayer(flight.SenderId,
                            "Your raven returned, but the outbox is full. Make room and it will try again.",
                            SourcePosition(flight), false);
                    }
                    return;
                }
                source.Save();
            }

            RavenNetwork.NotifyPlayer(flight.SenderId, "Your raven returned with the undelivered item.",
                SourcePosition(flight), false);
            RecordHistory(flight, returnedItemName, "Returned", flight.Reason ?? "");
            SetRavenAway(flight, false);
            Flights.Remove(flight);
            Save();
        }

        private static void RecordHistory(FlightRecord flight, string itemName, string status, string reason)
        {
            string senderName = KnownPlayerRegistry.TryGet(flight.SenderId, out KnownPlayer sender)
                ? sender.CharacterName
                : "Unknown";
            string recipientName = KnownPlayerRegistry.TryGet(flight.RecipientId, out KnownPlayer recipient)
                ? recipient.CharacterName
                : "Unknown";
            FlightHistoryStore.Record(flight.SenderId, senderName, flight.RecipientId, recipientName,
                itemName, status, flight.Mode, reason);
        }

        private static void RemoveSourceItem(LocatedItem located)
        {
            located.Access.Inventory.GetAllItems().Remove(located.Item);
            located.Access.Save();
        }

        private static LocatedItem FindFlightItem(FlightRecord flight)
        {
            ZDO source = CoopLocator.FindCoop(flight.SourceCoop);
            if (source == null) return null;
            CoopInventoryAccess access = CoopInventoryAccess.Load(source);
            SlotRange range = CoopLayout.Flight(Plugin.InboxSlots.Value);
            for (int i = range.Start; i < range.End; i++)
            {
                ItemDrop.ItemData item = access.ItemAt(i);
                if (item != null && FlightMetadata.FlightId(item) == flight.Id)
                {
                    return new LocatedItem { Access = access, Item = item, Slot = i };
                }
            }
            return null;
        }

        private static ZPackage SerializeItem(ItemDrop.ItemData item)
        {
            var temp = new Inventory("RavenCouriersDirect", null, 1, 1);
            ItemDrop.ItemData copy = item.Clone();
            copy.m_gridPos = new Vector2i(0, 0);
            temp.GetAllItems().Add(copy);
            var package = new ZPackage();
            temp.Save(package);
            return package;
        }

        private static Vector3 SourcePosition(FlightRecord flight)
        {
            ZDO source = CoopLocator.FindCoop(flight.SourceCoop);
            return source != null ? source.GetPosition() + Vector3.up * 1.5f : Vector3.zero;
        }

        private static Vector3 PlayerPosition(long playerId, Vector3 fallback)
        {
            Player player = Player.GetPlayer(playerId);
            return player != null ? player.transform.position + Vector3.up * 1.5f : fallback;
        }

        private static string ItemName(ItemDrop.ItemData item)
        {
            if (BookItem.IsBook(item))
            {
                string title = BookItem.GetTitle(item);
                return string.IsNullOrWhiteSpace(title) ? "Book" : "Book: " + title;
            }
            return Localization.instance != null ? Localization.instance.Localize(item.m_shared.m_name) : item.m_shared.m_name;
        }

        private static void RebuildFromWorld()
        {
            var receiptIds = new HashSet<string>();
            foreach (ZDO coop in CoopLocator.AllCoops())
            {
                coop.Set(RavenCoop.RavenAwayKey, false);
                CoopInventoryAccess access = CoopInventoryAccess.Load(coop);
                access.SyncUnreadCount(Plugin.InboxSlots.Value);
                foreach (ItemDrop.ItemData item in access.Inventory.GetAllItems())
                {
                    string receipt = FlightMetadata.ReceiptId(item);
                    if (!string.IsNullOrEmpty(receipt)) receiptIds.Add(receipt);
                }
            }

            var worldFlights = new List<FlightRecord>();
            var worldFlightIds = new HashSet<string>();
            foreach (ZDO coop in CoopLocator.AllCoops())
            {
                CoopInventoryAccess access = CoopInventoryAccess.Load(coop);
                SlotRange range = CoopLayout.Flight(Plugin.InboxSlots.Value);
                for (int i = range.Start; i < range.End; i++)
                {
                    ItemDrop.ItemData item = access.ItemAt(i);
                    if (item != null && FlightMetadata.TryRead(item, coop.m_uid, out FlightRecord record))
                    {
                        worldFlights.Add(record);
                        worldFlightIds.Add(record.Id);
                    }
                }
            }

            foreach (FlightRecord worldFlight in worldFlights)
            {
                FlightRecord existing = Flights.Find(f => f.Id == worldFlight.Id);
                if (existing != null) Flights.Remove(existing);
                if (!receiptIds.Contains(worldFlight.Id)) Flights.Add(worldFlight);
            }

            foreach (FlightRecord flight in new List<FlightRecord>(Flights))
            {
                if (receiptIds.Contains(flight.Id))
                {
                    LocatedItem sourceItem = FindFlightItem(flight);
                    if (sourceItem != null) RemoveSourceItem(sourceItem);
                    Flights.Remove(flight);
                    continue;
                }

                // Outbound and returning records must have their payload in the source
                // flight slot. If it is gone after a restart, the old flight is stale; do
                // not report a delivery failure for a payload that no longer exists.
                if ((flight.Status == FlightStatus.Outbound || flight.Status == FlightStatus.Returning)
                    && !worldFlightIds.Contains(flight.Id))
                {
                    Plugin.Info($"Discarded stale flight {flight.Id}: its payload is no longer in a coop.");
                    Flights.Remove(flight);
                }
            }

            foreach (FlightRecord flight in Flights)
            {
                SetRavenAway(flight, true);
            }
            Save();
        }

        private static void SetRavenAway(FlightRecord flight, bool away)
        {
            ZDO source = CoopLocator.FindCoop(flight.SourceCoop);
            if (source != null)
            {
                source.SetOwner(ZDOMan.GetSessionID());
                source.Set(RavenCoop.RavenAwayKey, away);
            }
        }

        private static void Save()
        {
            if (_worldUid == 0L) return;
            try
            {
                string path = FlightsPath(_worldUid);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
                {
                    writer.WriteLine(Header);
                    foreach (FlightRecord flight in Flights)
                    {
                        writer.WriteLine(string.Join("|",
                            "F",
                            flight.Id,
                            flight.SenderId.ToString(CultureInfo.InvariantCulture),
                            flight.RecipientId.ToString(CultureInfo.InvariantCulture),
                            FlightMetadata.FormatZdo(flight.SourceCoop),
                            FlightMetadata.FormatZdo(flight.DestinationBox),
                            ((int)flight.Mode).ToString(CultureInfo.InvariantCulture),
                            flight.DepartedAt.ToString("R", CultureInfo.InvariantCulture),
                            flight.OutboundDuration.ToString("R", CultureInfo.InvariantCulture),
                            flight.ReturnDuration.ToString("R", CultureInfo.InvariantCulture),
                            ((int)flight.Status).ToString(CultureInfo.InvariantCulture),
                            ToBase64(flight.Reason ?? "")));
                    }
                }
                File.Copy(temp, path, true);
                File.Delete(temp);
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not save flight state: " + ex);
            }
        }

        private static void Load(string path)
        {
            if (!File.Exists(path)) return;
            try
            {
                string[] lines = File.ReadAllLines(path);
                bool legacy = lines.Length > 0 && lines[0] == "RavenCouriersFlights1";
                if (lines.Length == 0 || (!legacy && lines[0] != Header)) return;
                for (int i = 1; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('|');
                    if (p.Length < (legacy ? 11 : 12) || p[0] != "F") continue;
                    if (!long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long sender)
                        || !long.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long recipient)
                        || !double.TryParse(p[7], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double departed)
                        || !double.TryParse(p[8], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double outbound)
                        || !int.TryParse(p[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mode))
                    {
                        continue;
                    }

                    int statusIndex = legacy ? 9 : 10;
                    if (!int.TryParse(p[statusIndex], NumberStyles.Integer, CultureInfo.InvariantCulture, out int status)) continue;
                    double returnDuration = outbound;
                    if (!legacy && !double.TryParse(p[9], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out returnDuration)) continue;

                    var record = new FlightRecord
                    {
                        Id = p[1],
                        SenderId = sender,
                        RecipientId = recipient,
                        SourceCoop = ParseZdo(p[4], ZDOID.None),
                        DestinationBox = ParseZdo(p[5], ZDOID.None),
                        Mode = (FlightMode)mode,
                        DepartedAt = departed,
                        OutboundDuration = outbound,
                        ReturnDuration = returnDuration,
                        Status = (FlightStatus)status,
                        Reason = FromBase64(p[legacy ? 10 : 11])
                    };
                    if (!Enum.IsDefined(typeof(FlightMode), record.Mode)) continue;
                    if (!Enum.IsDefined(typeof(FlightStatus), record.Status)) continue;
                    Flights.Add(record);
                }
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not load flight state: " + ex);
            }
        }

        private static ZDOID ParseZdo(string value, ZDOID fallback)
        {
            if (string.IsNullOrEmpty(value)) return fallback;
            int split = value.IndexOf(':');
            if (split <= 0) return fallback;
            return long.TryParse(value.Substring(0, split), NumberStyles.Integer, CultureInfo.InvariantCulture, out long user)
                && uint.TryParse(value.Substring(split + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id)
                ? new ZDOID(user, id)
                : fallback;
        }

        private static string FlightsPath(long worldUid) =>
            Path.Combine(BepInEx.Paths.ConfigPath, "RavenCouriers", "flights-" + worldUid + ".txt");

        private static string ToBase64(string value) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));

        private static string FromBase64(string value)
        {
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(value));
            }
            catch
            {
                return "";
            }
        }

        private sealed class LocatedItem
        {
            internal CoopInventoryAccess Access;
            internal ItemDrop.ItemData Item;
            internal int Slot;
        }
    }
}
