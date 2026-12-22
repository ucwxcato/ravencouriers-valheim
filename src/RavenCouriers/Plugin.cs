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
        public const string Version = "0.1.0";

        internal static Plugin Instance;

        // BaseUnityPlugin.Logger is protected, so other classes log through these.
        internal static void Info(string message) => Instance.Logger.LogInfo(message);
        internal static void Error(string message) => Instance.Logger.LogError(message);
        internal static ConfigEntry<float> FlightDurationSeconds;
        internal static ConfigEntry<float> DeliveryCheckSeconds;
        internal static ConfigEntry<int> OutboxMaxEntries;
        internal static ConfigEntry<int> InboxSlots;
        internal static ConfigEntry<bool> AllowSelfSend;

        private void Awake()
        {
            Instance = this;
            BindConfig();
            new HarmonyLib.Harmony(Guid).PatchAll(System.Reflection.Assembly.GetExecutingAssembly());
            Jotunn.Managers.GUIManager.OnCustomGUIAvailable += Coop.CoopPanel.OnCustomGUIAvailable;
            Jotunn.Managers.GUIManager.OnCustomGUIAvailable += Items.LetterEditor.OnCustomGUIAvailable;
            Coop.CoopPiece.Register();
            Items.LetterItem.Register();
            Jotunn.Managers.CommandManager.Instance.AddConsoleCommand(new Items.RcLetterCommand());
            Logger.LogInfo($"RavenCouriers {Version} loaded. Flight {FlightDurationSeconds.Value}s one way.");
        }

        private void BindConfig()
        {
            const string flight = "Flight";
            FlightDurationSeconds = Setting(flight, "FlightDurationSeconds", 300f, 5f, 86400f,
                "One-way flight time in seconds. The return trip takes the same time.");
            DeliveryCheckSeconds = Setting(flight, "DeliveryCheckSeconds", 5f, 1f, 60f,
                "How often the server checks for arrivals and returns, in seconds.");

            const string coop = "Coop";
            OutboxMaxEntries = SettingInt(coop, "OutboxMaxEntries", 8, 1, 16,
                "Item stacks that can be sent in one flight.");
            InboxSlots = SettingInt(coop, "InboxSlots", 16, 4, 32,
                "Inbox slots per coop. Applied when the coop is registered, so restart after changing it.");
            AllowSelfSend = Config.Bind(coop, "AllowSelfSend", false,
                new ConfigDescription("Allow a coop to send to itself. Off in the MVP.",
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
