using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace RavenCouriers.Pieces
{
    // Registers RC_WallParchment as a Hammer piece cloned from Valheim's sign for flat wall placement.
    // The vanilla Sign script and board visuals are stripped and replaced with the Parchment_2 visual.
    internal static class WallParchmentPiece
    {
        internal const string PieceName = "RC_WallParchment";
        internal const string BasePieceName = "sign";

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
                Plugin.Error($"RC_WallParchment: base '{BasePieceName}' was not found in PrefabManager.Cache. Piece not registered.");
                return;
            }

            GameObject visualPrefab = ParchmentVisual.LoadVisualPrefab();
            if (visualPrefab == null)
            {
                Plugin.Error("RC_WallParchment: parchment visual bundle is unavailable. The piece is not registered.");
                return;
            }

            Sprite icon = ParchmentVisual.LoadIcon() ?? basePrefab.GetComponent<Piece>()?.m_icon;

            var config = new PieceConfig
            {
                PieceTable = "Hammer",
                Category = "RavenCouriers",
                Name = "Wall Parchment",
                Description = "A parchment notice that mounts flat on a wall. Anyone can read it; writing or locking needs build access.",
                Icon = icon,
                Requirements = new[]
                {
                    new RequirementConfig { Item = "Wood", Amount = 1, Recover = true },
                    new RequirementConfig { Item = "Feathers", Amount = 1, Recover = true },
                    new RequirementConfig { Item = "Resin", Amount = 1, Recover = true }
                }
            };

            var piece = new CustomPiece(PieceName, BasePieceName, config);
            GameObject prefab = piece.PiecePrefab;

            foreach (Sign sign in prefab.GetComponentsInChildren<Sign>(true))
            {
                UnityEngine.Object.DestroyImmediate(sign);
            }

            ParchmentVisual.Apply(prefab, visualPrefab);
            prefab.AddComponent<WallParchment>();
            PieceManager.Instance.AddPiece(piece);
            _registered = true;

            Plugin.Info($"RC_WallParchment registered on '{BasePieceName}' with the stripped parchment visual.");
        }
    }
}
