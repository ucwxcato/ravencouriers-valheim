using System;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace RavenCouriers.Coop
{
    // Registers the RC_Coop build piece. The base is the vanilla beehive, placed the same way as a bee's nest.
    // The beehive has no storage, so a native Container is added. The spike showed that a Container added this way
    // keeps its contents across save, quit, and reload (2026-11-30, RC_CoopHive).
    //
    // The visual is still the vanilla beehive. The bird house AssetBundle replaces it once it is built.
    internal static class CoopPiece
    {
        internal const string PieceName = "RC_Coop";
        internal const string BasePieceName = "piece_beehive";

        private static bool _registered;

        internal static void Register()
        {
            PrefabManager.OnVanillaPrefabsAvailable += RegisterWhenReady;
        }

        private static void RegisterWhenReady()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterWhenReady;
            if (_registered) return;

            GameObject basePrefab = PrefabManager.Cache.GetPrefab<GameObject>(BasePieceName);
            if (basePrefab == null)
            {
                Plugin.Error($"RC_Coop: base '{BasePieceName}' was not found in PrefabManager.Cache. Coop not registered.");
                return;
            }

            Sprite icon = BirdHouseVisual.LoadIcon() ?? basePrefab.GetComponent<Piece>()?.m_icon;
            GameObject visualPrefab = BirdHouseVisual.LoadVisualPrefab();

            var config = new PieceConfig
            {
                PieceTable = "Hammer",
                Category = "RavenCouriers",
                Name = "Raven Coop",
                Description = "Trains and houses messenger ravens. Name it, nest a raven, and send items to another coop.",
                Icon = icon,
                Requirements = new[]
                {
                    new RequirementConfig { Item = "Wood", Amount = 10, Recover = true }
                }
            };

            var piece = new CustomPiece(PieceName, BasePieceName, config);
            GameObject prefab = piece.PiecePrefab;

            foreach (Beehive hive in prefab.GetComponents<Beehive>())
            {
                UnityEngine.Object.DestroyImmediate(hive);
            }

            // The beehive LODGroup re-enables its old new/worn/broken and bee renderers at runtime.
            // Remove it so the custom bird-house visual is the only visible mesh.
            foreach (LODGroup lod in prefab.GetComponents<LODGroup>())
            {
                UnityEngine.Object.DestroyImmediate(lod);
            }

            // The beehive's buzzing comes from its own audio children ("SFX" and "bees" in the vanilla prefab),
            // not from the Beehive script. Strip them so a coop is silent.
            foreach (AudioSource source in prefab.GetComponentsInChildren<AudioSource>(true))
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
            foreach (ZSFX sfx in prefab.GetComponentsInChildren<ZSFX>(true))
            {
                UnityEngine.Object.DestroyImmediate(sfx);
            }

            Container container = prefab.GetComponent<Container>();
            if (container == null) container = prefab.AddComponent<Container>();
            container.m_name = "Raven Coop";
            // Fixed grid that fits every section for any inbox size in config (see CoopLayout).
            container.m_width = CoopLayout.ColumnCount;
            container.m_height = CoopLayout.RowCount;

            if (visualPrefab != null) BirdHouseVisual.Apply(prefab, visualPrefab, basePrefab);
            prefab.AddComponent<RavenCoop>();
            PieceManager.Instance.AddPiece(piece);
            _registered = true;

            Plugin.Info(
                $"RC_Coop registered on '{BasePieceName}' with a {container.m_width}x{container.m_height} Container.");
        }
    }
}
