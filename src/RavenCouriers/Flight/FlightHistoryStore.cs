using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RavenCouriers.Flight
{
    // Server-side per-world delivery history persistence.
    internal static class FlightHistoryStore
    {
        private static readonly FlightHistoryLog Log = new FlightHistoryLog();
        private static long _worldUid;

        internal static void EnsureLoaded()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNet.instance.GetWorld() == null) return;
            long worldUid = ZNet.instance.GetWorldUID();
            if (worldUid == 0L || worldUid == _worldUid) return;

            Reset();
            _worldUid = worldUid;
            Load(HistoryPath(worldUid));
        }

        internal static void Reset()
        {
            Log.Clear();
            _worldUid = 0L;
        }

        internal static void Record(long senderId, string senderName, long recipientId, string recipientName,
            string itemName, string status, FlightMode mode, string reason = "")
        {
            EnsureLoaded();
            if (_worldUid == 0L) return;

            Log.Record(new FlightHistoryEntry
            {
                TimestampUtcTicks = DateTime.UtcNow.Ticks,
                SenderId = senderId,
                SenderName = senderName ?? "",
                RecipientId = recipientId,
                RecipientName = recipientName ?? "",
                ItemName = itemName ?? "",
                Status = status ?? "",
                Mode = mode == FlightMode.Direct ? "Direct" : "Box",
                Reason = reason ?? ""
            });
            Save();
        }

        internal static List<FlightHistoryEntry> ForCharacter(long characterId, int maxEntries)
        {
            EnsureLoaded();
            return Log.ForCharacter(characterId, maxEntries);
        }

        private static void Load(string path)
        {
            if (!File.Exists(path)) return;
            try
            {
                Log.LoadLines(File.ReadAllLines(path));
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not load flight history: " + ex);
            }
        }

        private static void Save()
        {
            if (_worldUid == 0L) return;
            try
            {
                string path = HistoryPath(_worldUid);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
                {
                    foreach (string line in Log.SerializeLines())
                    {
                        writer.WriteLine(line);
                    }
                }
                File.Copy(temp, path, true);
                File.Delete(temp);
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not save flight history: " + ex);
            }
        }

        private static string HistoryPath(long worldUid) =>
            Path.Combine(BepInEx.Paths.ConfigPath, "RavenCouriers", "history-" + worldUid + ".txt");
    }
}
