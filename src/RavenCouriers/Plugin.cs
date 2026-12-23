using BepInEx;
using BepInEx.Configuration;
using Jotunn.Configs;
using Jotunn.Managers;
using Jotunn.Utils;

namespace RavenCouriers
{
    [BepInPlugin(Guid, "RavenCouriers", Version)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Patch)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.vhouseholds.ravencouriers";
        public const string Version = "0.2.0";

        internal static Plugin Instance;

        // BaseUnityPlugin.Logger is protected, so other classes log through these.
        internal static void Info(string message) => Instance.Logger.LogInfo(message);
        internal static void Error(string message) => Instance.Logger.LogError(message);
        internal static ConfigEntry<float> SecondsToRecipient;
        internal static ConfigEntry<float> SecondsToReturn;
        internal static ConfigEntry<float> DeliveryCheckSeconds;
        internal static ConfigEntry<int> OutboxMaxEntries;
        internal static ConfigEntry<int> InboxSlots;
        internal static ConfigEntry<int> SendCooldownSeconds;
        internal static ConfigEntry<bool> AllowSelfSend;
        internal static ConfigEntry<bool> EnableCourierSounds;
        internal static ConfigEntry<bool> EnableUnreadRune;
        internal static ConfigEntry<int> HistoryMaxEntries;
        internal static ConfigEntry<bool> RequireBoundBookToSend;

        private void Awake()
        {
            Instance = this;
            BindConfig();
            new HarmonyLib.Harmony(Guid).PatchAll(System.Reflection.Assembly.GetExecutingAssembly());
            Jotunn.Managers.GUIManager.OnCustomGUIAvailable += Coop.CoopPanel.OnCustomGUIAvailable;
            Jotunn.Managers.GUIManager.OnCustomGUIAvailable += Items.LetterEditor.OnCustomGUIAvailable;
            Jotunn.Managers.GUIManager.OnCustomGUIAvailable += Items.BookEditor.OnCustomGUIAvailable;
            Coop.CoopPiece.Register();
            Pieces.WallParchmentPiece.Register();
            Items.LetterItem.Register();
            Items.BookItem.Register();
            Jotunn.Managers.CommandManager.Instance.AddConsoleCommand(new Items.RcLetterCommand());
            Jotunn.Managers.CommandManager.Instance.AddConsoleCommand(new Items.RcBookCommand());
            var runtime = new UnityEngine.GameObject("RavenCouriersRuntime");
            UnityEngine.Object.DontDestroyOnLoad(runtime);
            runtime.AddComponent<Net.RavenRuntime>();
            Logger.LogInfo($"RavenCouriers {Version} loaded. Recipient flight {SecondsToRecipient.Value}s, return {SecondsToReturn.Value}s.");
        }

        private void BindConfig()
        {
            const string flight = "Flight";
            SecondsToRecipient = Setting(flight, "SecondsToRecipient", 10f, 1f, 86400f,
                "Seconds for the item to reach its recipient.");
            SecondsToReturn = Setting(flight, "SecondsToReturn", 10f, 1f, 86400f,
                "Seconds for the raven to fly home after delivery.");
            DeliveryCheckSeconds = Setting(flight, "DeliveryCheckSeconds", 1f, 1f, 60f,
                "How often the server checks for arrivals and returns, in seconds.");

            const string coop = "Coop";
            OutboxMaxEntries = SettingInt(coop, "OutboxMaxEntries", 8, 1, 16,
                "Outbox slots. Each slot holds one item unit per flight.");
            InboxSlots = SettingInt(coop, "InboxSlots", 16, 4, 32,
                "Inbox slots per coop. Applied when the coop is registered, so restart after changing it.");
            SendCooldownSeconds = SettingInt(coop, "SendCooldownSeconds", 90, 0, 3600,
                "Cooldown per sender character and recipient character, in seconds.");
            AllowSelfSend = Config.Bind(coop, "AllowSelfSend", false,
                new ConfigDescription("Allow a coop to send to itself. Off in the MVP.",
                    null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
            EnableUnreadRune = Config.Bind(coop, "EnableUnreadRune", true,
                "Show the glowing unread rune on coops with items in their inbox.");
            HistoryMaxEntries = SettingInt(coop, "HistoryMaxEntries", 20, 5, 50,
                "Max history entries returned per character when opening a coop panel.");

            const string audio = "Audio";
            EnableCourierSounds = Config.Bind(audio, "EnableCourierSounds", true,
                "Play raven take-off, arrival, and return sound effects locally.");

            const string items = "Items";
            RequireBoundBookToSend = Config.Bind(items, "RequireBoundBookToSend", true,
                new ConfigDescription("Require RC_Book to be bound/signed before a raven can carry it.",
                    null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
        }

        private ConfigEntry<float> Setting(string section, string key, float value, float min, float max, string description) =>
            Config.Bind(section, key, value, new ConfigDescription(description,
                new AcceptableValueRange<float>(min, max),
                new ConfigurationManagerAttributes { IsAdminOnly = true }));

        private ConfigEntry<int> SettingInt(string section, string key, int value, int min, int max, string description) =>
            Config.Bind(section, key, value, new ConfigDescription(description,
                new AcceptableValueRange<int>(min, max),
                new ConfigurationManagerAttributes { IsAdminOnly = true }));
    }
}
