using System.IO;
using System.Reflection;
using UnityEngine;

namespace RavenCouriers.Coop
{
    // Loads the bird house AssetBundle embedded in the plugin and applies it to the coop piece.
    // The bundle holds the visual prefab (origin at the bottom centre, scaled to 1.2 m) and a 256x256 build-menu icon.
    internal static class BirdHouseVisual
    {
        internal const string BundleResource = "ravencouriers_birdhouse";
        internal const string VisualName = "RC_BirdHouse_Visual";
        internal const string IconName = "RC_BirdHouse_Icon";

        // Valheim's piece shader. Shader.Find returns null if the name is wrong, which is logged below.
        internal const string ValheimShader = "Custom/Piece";

        private static AssetBundle _bundle;

        internal static Sprite LoadIcon()
        {
            return TryLoadBundle() ? FindAsset<Sprite>(IconName) : null;
        }

        internal static GameObject LoadVisualPrefab()
        {
            return TryLoadBundle() ? FindAsset<GameObject>(VisualName) : null;
        }

        // Replace the beehive's visuals with the bird house. The beehive's colliders and its Piece/ZNetView stay.
        internal static void Apply(GameObject pieceRoot, GameObject visualPrefab, GameObject basePrefab)
        {
            foreach (Renderer renderer in pieceRoot.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            GameObject visual = Object.Instantiate(visualPrefab, pieceRoot.transform);
            visual.name = "RC_BirdHouse_Visual_Instance";

            Shader shader = FindPieceShader(basePrefab);
            if (shader == null) shader = Shader.Find(ValheimShader);
            if (shader == null)
            {
                Plugin.Error("No Valheim piece shader was found, so the bird house keeps its imported material and may render magenta.");
                return;
            }

            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (source == null) continue;

                    Texture baseTexture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.mainTexture;
                    var material = new Material(shader) { color = Color.white };
                    if (baseTexture != null) material.mainTexture = baseTexture;
                    materials[i] = material;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static Shader FindPieceShader(GameObject basePrefab)
        {
            if (basePrefab == null) return null;

            foreach (Renderer renderer in basePrefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && material.shader != null) return material.shader;
                }
            }
            return null;
        }

        private static bool TryLoadBundle()
        {
            if (_bundle != null) return true;

            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundleResource))
            {
                if (stream == null)
                {
                    Plugin.Error($"Bird house bundle resource '{BundleResource}' is missing from the DLL.");
                    return false;
                }

                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    _bundle = AssetBundle.LoadFromMemory(buffer.ToArray());
                }
            }

            if (_bundle == null)
            {
                Plugin.Error("AssetBundle.LoadFromMemory returned null for the bird house bundle.");
                return false;
            }
            return true;
        }

        private static T FindAsset<T>(string name) where T : Object
        {
            foreach (T asset in _bundle.LoadAllAssets<T>())
            {
                if (asset != null && asset.name == name) return asset;
            }
            Plugin.Error($"Bird house bundle has no {typeof(T).Name} named '{name}'.");
            return null;
        }
    }
}
