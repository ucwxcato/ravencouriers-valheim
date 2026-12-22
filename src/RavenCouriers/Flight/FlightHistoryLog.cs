using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RavenCouriers.Flight
{
    internal sealed class FlightHistoryEntry
    {
        internal long TimestampUtcTicks;
        internal long SenderId;
        internal string SenderName = "";
        internal long RecipientId;
        internal string RecipientName = "";
        internal string ItemName = "";
        internal string Status = "";
        internal string Mode = "";
        internal string Reason = "";
    }

    // Pure C# ring-buffered delivery history log with Base64-safe pipe-delimited serialization.
    internal sealed class FlightHistoryLog
    {
        internal const string Header = "RavenCouriersHistory1";
        internal const int MaxWorldHistory = 500;

        private readonly List<FlightHistoryEntry> _entries = new List<FlightHistoryEntry>();

        internal int Count => _entries.Count;

        internal void Clear() => _entries.Clear();

        internal void Record(FlightHistoryEntry entry)
        {
            if (entry == null) return;
            _entries.Add(entry);
            Trim();
        }

        internal List<FlightHistoryEntry> ForCharacter(long characterId, int maxEntries)
        {
            var result = new List<FlightHistoryEntry>();
            if (characterId == 0L || maxEntries <= 0) return result;

            for (int i = _entries.Count - 1; i >= 0 && result.Count < maxEntries; i--)
            {
                FlightHistoryEntry entry = _entries[i];
                if (entry.SenderId == characterId || entry.RecipientId == characterId)
                {
                    result.Add(entry);
                }
            }
            return result;
        }

        internal List<string> SerializeLines()
        {
            var lines = new List<string>(_entries.Count + 1) { Header };
            foreach (FlightHistoryEntry entry in _entries)
            {
                lines.Add(string.Join("|",
                    "H",
                    entry.TimestampUtcTicks.ToString(CultureInfo.InvariantCulture),
                    entry.SenderId.ToString(CultureInfo.InvariantCulture),
                    ToBase64(entry.SenderName ?? ""),
                    entry.RecipientId.ToString(CultureInfo.InvariantCulture),
                    ToBase64(entry.RecipientName ?? ""),
                    ToBase64(entry.ItemName ?? ""),
                    ToBase64(entry.Status ?? ""),
                    ToBase64(entry.Mode ?? ""),
                    ToBase64(entry.Reason ?? "")));
            }
            return lines;
        }

        internal void LoadLines(string[] lines)
        {
            _entries.Clear();
            if (lines == null || lines.Length == 0 || lines[0] != Header) return;

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('|');
                if (parts.Length < 10 || parts[0] != "H") continue;

                if (!long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks)
                    || !long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long senderId)
                    || !long.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out long recipientId))
                {
                    continue;
                }

                _entries.Add(new FlightHistoryEntry
                {
                    TimestampUtcTicks = ticks,
                    SenderId = senderId,
                    SenderName = FromBase64(parts[3]),
                    RecipientId = recipientId,
                    RecipientName = FromBase64(parts[5]),
                    ItemName = FromBase64(parts[6]),
                    Status = FromBase64(parts[7]),
                    Mode = FromBase64(parts[8]),
                    Reason = FromBase64(parts[9])
                });
            }

            Trim();
        }

        private void Trim()
        {
            if (_entries.Count > MaxWorldHistory)
            {
                _entries.RemoveRange(0, _entries.Count - MaxWorldHistory);
            }
        }

        private static string ToBase64(string value) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));

        private static string FromBase64(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(value));
            }
            catch
            {
                return "";
            }
        }
    }
}
