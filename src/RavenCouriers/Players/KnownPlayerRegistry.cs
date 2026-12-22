using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace RavenCouriers.Players
{
    internal sealed class KnownPlayer
    {
        internal long PlayerId;
        internal string CharacterName;
        internal long LastSeenUtcTicks;
        internal long BoxUserId;
        internal uint BoxId;

        internal bool HasBox => BoxId != 0;
    }

    // Server-only, world-keyed character directory. Valheim's player ID is per character profile,
    // so a player's alternate character is deliberately a different recipient.
    internal static class KnownPlayerRegistry
    {
        private const string Header = "RavenCouriersRegistry1";
        private static readonly Dictionary<long, KnownPlayer> Players = new Dictionary<long, KnownPlayer>();
        private static readonly Dictionary<string, long> CooldownEndsUtcTicks = new Dictionary<string, long>();
        private static long _worldUid;

        internal static void EnsureLoaded()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || ZNet.instance.GetWorld() == null)
            {
                return;
            }

            long worldUid = ZNet.instance.GetWorldUID();
            if (worldUid == 0L || worldUid == _worldUid) return;

            Reset();
            _worldUid = worldUid;
            Load(RegistryPath(worldUid));
        }

        internal static void Reset()
        {
            Players.Clear();
            CooldownEndsUtcTicks.Clear();
            _worldUid = 0L;
        }

        internal static void Seen(long playerId, string characterName)
        {
            if (playerId == 0L) return;

            string cleanName = string.IsNullOrWhiteSpace(characterName) ? "Unknown character" : characterName.Trim();
            if (!Players.TryGetValue(playerId, out KnownPlayer player))
            {
                player = new KnownPlayer { PlayerId = playerId, CharacterName = cleanName };
                Players[playerId] = player;
                player.LastSeenUtcTicks = DateTime.UtcNow.Ticks;
                Save();
                return;
            }

            bool changed = false;
            if (player.CharacterName != cleanName)
            {
                player.CharacterName = cleanName;
                changed = true;
            }
            if (player.LastSeenUtcTicks == 0L)
            {
                player.LastSeenUtcTicks = DateTime.UtcNow.Ticks;
                changed = true;
            }
            if (changed) Save();
        }

        internal static void Touch(long playerId)
        {
            if (!Players.TryGetValue(playerId, out KnownPlayer player)) return;
            player.LastSeenUtcTicks = DateTime.UtcNow.Ticks;
        }

        internal static void SetBox(long playerId, ZDOID box)
        {
            if (playerId == 0L || !Players.TryGetValue(playerId, out KnownPlayer player)) return;
            if (player.BoxUserId == box.UserID && player.BoxId == box.ID) return;

            player.BoxUserId = box.UserID;
            player.BoxId = box.ID;
            Save();
        }

        internal static ZDOID GetBox(long playerId)
        {
            if (!Players.TryGetValue(playerId, out KnownPlayer player) || !player.HasBox)
            {
                return ZDOID.None;
            }
            return new ZDOID(player.BoxUserId, player.BoxId);
        }

        internal static bool TryGet(long playerId, out KnownPlayer player) => Players.TryGetValue(playerId, out player);

        internal static List<KnownPlayer> Snapshot()
        {
            var result = new List<KnownPlayer>(Players.Values);
            result.Sort((a, b) =>
            {
                int byName = string.Compare(a.CharacterName, b.CharacterName, StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName : a.PlayerId.CompareTo(b.PlayerId);
            });
            return result;
        }

        internal static double CooldownRemainingSeconds(long senderId, long recipientId)
        {
            if (!CooldownEndsUtcTicks.TryGetValue(CooldownKey(senderId, recipientId), out long endTicks))
            {
                return 0d;
            }

            double remaining = new DateTime(endTicks, DateTimeKind.Utc).Subtract(DateTime.UtcNow).TotalSeconds;
            if (remaining <= 0d)
            {
                CooldownEndsUtcTicks.Remove(CooldownKey(senderId, recipientId));
                return 0d;
            }
            return remaining;
        }

        internal static void StartCooldown(long senderId, long recipientId, double seconds)
        {
            if (seconds <= 0d)
            {
                CooldownEndsUtcTicks.Remove(CooldownKey(senderId, recipientId));
                Save();
                return;
            }

            CooldownEndsUtcTicks[CooldownKey(senderId, recipientId)] = DateTime.UtcNow.AddSeconds(seconds).Ticks;
            Save();
        }

        internal static void Save()
        {
            if (_worldUid == 0L) return;

            try
            {
                string path = RegistryPath(_worldUid);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
                {
                    writer.WriteLine(Header);
                    foreach (KnownPlayer player in Players.Values)
                    {
                        writer.WriteLine(string.Join("|",
                            "P",
                            player.PlayerId.ToString(CultureInfo.InvariantCulture),
                            ToBase64(player.CharacterName),
                            player.LastSeenUtcTicks.ToString(CultureInfo.InvariantCulture),
                            player.BoxUserId.ToString(CultureInfo.InvariantCulture),
                            player.BoxId.ToString(CultureInfo.InvariantCulture)));
                    }

                    long now = DateTime.UtcNow.Ticks;
                    var expired = new List<string>();
                    foreach (KeyValuePair<string, long> pair in CooldownEndsUtcTicks)
                    {
                        if (pair.Value <= now)
                        {
                            expired.Add(pair.Key);
                            continue;
                        }
                        writer.WriteLine("C|" + pair.Key + "|" + pair.Value.ToString(CultureInfo.InvariantCulture));
                    }
                    foreach (string key in expired) CooldownEndsUtcTicks.Remove(key);
                }

                File.Copy(temp, path, true);
                File.Delete(temp);
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not save the known-player registry: " + ex);
            }
        }

        private static void Load(string path)
        {
            if (!File.Exists(path)) return;

            try
            {
                string[] lines = File.ReadAllLines(path);
                if (lines.Length == 0 || lines[0] != Header)
                {
                    Plugin.Error("Known-player registry has an unknown format: " + path);
                    return;
                }

                for (int i = 1; i < lines.Length; i++)
                {
                    string[] parts = lines[i].Split('|');
                    if (parts.Length >= 6 && parts[0] == "P"
                        && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long playerId)
                        && long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long lastSeen)
                        && long.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out long boxUser)
                        && uint.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint boxId))
                    {
                        Players[playerId] = new KnownPlayer
                        {
                            PlayerId = playerId,
                            CharacterName = FromBase64(parts[2]),
                            LastSeenUtcTicks = lastSeen,
                            BoxUserId = boxUser,
                            BoxId = boxId
                        };
                    }
                    else if (parts.Length == 4 && parts[0] == "C"
                        && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long sender)
                        && long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long recipient)
                        && long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long endTicks))
                    {
                        if (endTicks > DateTime.UtcNow.Ticks)
                        {
                            CooldownEndsUtcTicks[CooldownKey(sender, recipient)] = endTicks;
                        }
                    }
                }
                Plugin.Info($"Loaded {Players.Count} known characters for world {_worldUid}.");
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not load the known-player registry: " + ex);
            }
        }

        private static string RegistryPath(long worldUid) =>
            Path.Combine(BepInEx.Paths.ConfigPath, "RavenCouriers", "players-" + worldUid + ".txt");

        private static string CooldownKey(long sender, long recipient) =>
            sender.ToString(CultureInfo.InvariantCulture) + "|" + recipient.ToString(CultureInfo.InvariantCulture);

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
                return "Unknown character";
            }
        }
    }
}