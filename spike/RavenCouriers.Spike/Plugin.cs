// Phase 0 spike. Throwaway: proves the four open runtime questions in the RavenCouriers devplan.
// Not the mod. Do not ship. Remove before the real RavenCouriers plugin is built.
//
// Console commands (run in the game console with ~):
//   rc_spike_raven   spawn a procedural raven in front of you for 60 s (visibility check)
//   rc_spike_item    add a test item with m_customData["rc_spike"]="1" to your inventory
//   rc_spike_check   list inventory items that still carry rc_spike in m_customData
//
// Coop test: place "RC Coop (spike)" from the Hammer menu (category RavenCouriers).
// Put Wood in its chest, save, quit, reload. The log shows whether the name in ZDO and the chest
// contents survived. Log lines are prefixed [SPIKE].
using System.Collections;
using BepInEx;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace RavenCouriers.Spike
{
    [BepInPlugin(Guid, "RavenCouriers.Spike", "0.0.1")]
    [BepInDependency(Jotunn.Main.ModGuid)]
    public sealed class SpikePlugin : BaseUnityPlugin
    {
        public const string Guid = "com.vhouseholds.ravencouriers.spike";
        internal const string CoopPieceName = "RC_Coop";
        internal const string BasePieceName = "piece_chest_wood";
        internal const string HiveCoopPieceName = "RC_CoopHive";
        internal const string HivePieceName = "piece_beehive";
        internal static SpikePlugin Instance;

        internal static void Log(string message)
        {
            if (Instance) Instance.Logger.LogInfo("[SPIKE] " + message);
        }

        private void Awake()
        {
            Instance = this;
            PrefabManager.OnVanillaPrefabsAvailable += RegisterCoop;
            CommandManager.Instance.AddConsoleCommand(new RcSpikeRaven());
            CommandManager.Instance.AddConsoleCommand(new RcSpikeItem());
            CommandManager.Instance.AddConsoleCommand(new RcSpikeCheck());
            Log("loaded; waiting for vanilla prefabs");
        }

        private void RegisterCoop()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterCoop;

            GameObject basePrefab = PrefabManager.Cache.GetPrefab<GameObject>(BasePieceName);
            Log($"base '{BasePieceName}' in PrefabManager.Cache: {basePrefab != null}");
            if (basePrefab == null) return;

            var config = new PieceConfig
            {
                PieceTable = "Hammer",
                Category = "RavenCouriers",
                Name = "RC Coop (spike)",
                Description = "Phase 0 spike coop. Not the mod.",
                Icon = basePrefab.GetComponent<Piece>()?.m_icon,
                Requirements = new[]
                {
                    new RequirementConfig { Item = "Wood", Amount = 1, Recover = true }
                }
            };

            var piece = new CustomPiece(CoopPieceName, BasePieceName, config);
            piece.PiecePrefab.AddComponent<SpikeCoop>();
            PieceManager.Instance.AddPiece(piece);
            Log($"registered '{CoopPieceName}' cloned from '{BasePieceName}'");
            RegisterHiveCoop();
        }

        private void RegisterHiveCoop()
        {
            GameObject hive = PrefabManager.Cache.GetPrefab<GameObject>(HivePieceName);
            Log($"base '{HivePieceName}' in PrefabManager.Cache: {hive != null}");
            if (hive == null) return;

            var config = new PieceConfig
            {
                PieceTable = "Hammer",
                Category = "RavenCouriers",
                Name = "RC Coop (beehive spike)",
                Description = "Phase 0 spike: beehive base with a Container. Not the mod.",
                Icon = hive.GetComponent<Piece>()?.m_icon,
                Requirements = new[]
                {
                    new RequirementConfig { Item = "Wood", Amount = 1, Recover = true }
                }
            };

            var piece = new CustomPiece(HiveCoopPieceName, HivePieceName, config);
            GameObject prefab = piece.PiecePrefab;

            // The beehive has honey logic and no storage. Remove the honey behavior and add a native Container.
            foreach (Beehive beehive in prefab.GetComponents<Beehive>())
            {
                Object.DestroyImmediate(beehive);
            }
            Container container = prefab.GetComponent<Container>();
            if (container == null) container = prefab.AddComponent<Container>();
            container.m_name = "RC Coop";
            container.m_width = 4;
            container.m_height = 2;

            prefab.AddComponent<SpikeCoop>();
            PieceManager.Instance.AddPiece(piece);
            Log($"registered '{HiveCoopPieceName}' cloned from '{HivePieceName}' with a Container ({container.m_width}x{container.m_height})");
        }
    }

    // Attached to the cloned coop. Reads and writes a ZDO name and reports the native Container contents
    // a few seconds after load, so the native load has finished first.
    internal sealed class SpikeCoop : MonoBehaviour
    {
        private const string NameKey = "rc_spike_name";

        private void Start()
        {
            StartCoroutine(Report());
        }

        private IEnumerator Report()
        {
            yield return new WaitForSeconds(3f);

            string zdoName = "(no ZNetView/ZDO)";
            var view = GetComponent<ZNetView>();
            if (view != null && view.IsValid())
            {
                ZDO zdo = view.GetZDO();
                string existing = zdo.GetString(NameKey, "");
                if (string.IsNullOrEmpty(existing))
                {
                    if (view.IsOwner())
                    {
                        existing = "coop-" + Random.Range(1000, 9999);
                        zdo.Set(NameKey, existing);
                        SpikePlugin.Log($"coop '{name}': no ZDO name yet, wrote '{existing}' (owner)");
                    }
                    else
                    {
                        SpikePlugin.Log($"coop '{name}': no ZDO name and this client is not the owner");
                    }
                }
                else
                {
                    SpikePlugin.Log($"coop '{name}': ZDO name loaded as '{existing}'");
                }
                zdoName = existing;
            }

            var container = GetComponent<Container>();
            string items = container == null ? "(no Container)" : container.GetInventory().NrOfItems().ToString();
            SpikePlugin.Log($"coop '{name}' zdoName='{zdoName}' containerItems={items}");
        }
    }

    // Procedural raven: primitives with two flapping wing pivots. Local-only (not networked).
    internal sealed class RcSpikeRaven : ConsoleCommand
    {
        public override string Name => "rc_spike_raven";
        public override string Help => "Spawn a procedural raven in front of you for 60 seconds.";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null)
            {
                SpikePlugin.Log("rc_spike_raven: no local player");
                return;
            }

            var root = new GameObject("RC_SpikeRaven");
            root.transform.position = player.transform.position + player.transform.forward * 3f + Vector3.up * 2.5f;
            root.transform.rotation = Quaternion.LookRotation(player.transform.forward, Vector3.up);

            var body = Primitive(PrimitiveType.Capsule, root.transform, Vector3.zero, new Vector3(0.14f, 0.22f, 0.14f));
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Primitive(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.14f, 0.22f), Vector3.one * 0.13f);

            var flapper = root.AddComponent<SpikeFlapper>();
            flapper.Left = MakeWing(root.transform, new Vector3(-0.05f, 0f, 0f), -1f);
            flapper.Right = MakeWing(root.transform, new Vector3(0.05f, 0f, 0f), 1f);

            Object.Destroy(root, 60f);
            SpikePlugin.Log($"rc_spike_raven: spawned at {root.transform.position} (visible for 60 s, local only)");
        }

        private static Transform MakeWing(Transform parent, Vector3 pivotPos, float side)
        {
            var pivot = new GameObject("WingPivot").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotPos;
            var wing = Primitive(PrimitiveType.Cube, pivot, new Vector3(0.25f * side, 0f, 0f), new Vector3(0.5f, 0.02f, 0.2f));
            wing.localRotation = Quaternion.identity;
            return pivot;
        }

        private static Transform Primitive(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            return go.transform;
        }
    }

    internal sealed class SpikeFlapper : MonoBehaviour
    {
        public Transform Left;
        public Transform Right;

        private void Update()
        {
            float angle = Mathf.Sin(Time.time * 10f) * 35f;
            if (Left) Left.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (Right) Right.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }

    // Adds a non-stacking vanilla item with custom data, to test m_customData surviving drop and pickup.
    internal sealed class RcSpikeItem : ConsoleCommand
    {
        public override string Name => "rc_spike_item";
        public override string Help => "Add a test item with m_customData rc_spike=1 to your inventory.";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null)
            {
                SpikePlugin.Log("rc_spike_item: no local player");
                return;
            }

            GameObject prefab = ObjectDB.instance.GetItemPrefab("Club") ?? ObjectDB.instance.GetItemPrefab("Wood");
            if (prefab == null)
            {
                SpikePlugin.Log("rc_spike_item: no test item prefab found");
                return;
            }

            ItemDrop.ItemData data = prefab.GetComponent<ItemDrop>().m_itemData.Clone();
            data.m_stack = 1;
            // The cloned prefab data has no drop prefab until the item prefab has woken up. Without this,
            // dropping the item throws "The Object you want to instantiate is null" (seen 2026-11-30).
            data.m_dropPrefab = prefab;
            if (data.m_customData == null) data.m_customData = new System.Collections.Generic.Dictionary<string, string>();
            data.m_customData["rc_spike"] = "1";

            bool added = player.GetInventory().AddItem(data);
            SpikePlugin.Log($"rc_spike_item: added '{data.m_shared.m_name}' with rc_spike=1, accepted={added}");
        }
    }

    internal sealed class RcSpikeCheck : ConsoleCommand
    {
        public override string Name => "rc_spike_check";
        public override string Help => "List inventory items that still carry m_customData rc_spike.";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null)
            {
                SpikePlugin.Log("rc_spike_check: no local player");
                return;
            }

            int found = 0;
            foreach (ItemDrop.ItemData item in player.GetInventory().GetAllItems())
            {
                if (item.m_customData != null && item.m_customData.TryGetValue("rc_spike", out string value))
                {
                    found++;
                    SpikePlugin.Log($"rc_spike_check: '{item.m_shared.m_name}' still has rc_spike={value}");
                }
            }
            SpikePlugin.Log($"rc_spike_check: {found} item(s) with rc_spike found");
        }
    }
}
