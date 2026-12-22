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
        internal const float VisualScaleMultiplier = 2f;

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
            // The beehive's LODGroup would re-enable its old renderers after this method disables them.
            foreach (LODGroup lod in pieceRoot.GetComponents<LODGroup>())
            {
                Object.DestroyImmediate(lod);
            }

            foreach (ParticleSystem particles in pieceRoot.GetComponentsInChildren<ParticleSystem>(true))
            {
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (particles.gameObject != pieceRoot) particles.gameObject.SetActive(false);
            }

            foreach (Renderer renderer in pieceRoot.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            GameObject visual = Object.Instantiate(visualPrefab, pieceRoot.transform);
            visual.name = "RC_BirdHouse_Visual_Instance";
            // The source bundle is built at 1.2 m; the owner wants the raven coop twice that size.
            visual.transform.localScale *= VisualScaleMultiplier;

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
                    materials[i] = CreatePieceMaterial(source, shader);
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static Material CreatePieceMaterial(Material source, Shader shader)
        {
            Texture baseTexture = GetTexture(source, "baseColorTexture");
            if (baseTexture == null) baseTexture = GetTexture(source, "_BaseMap");
            if (baseTexture == null) baseTexture = GetTexture(source, "_MainTex");

            Texture normalTexture = GetTexture(source, "normalTexture");
            if (normalTexture == null) normalTexture = GetTexture(source, "_BumpMap");

            Color color = source.HasProperty("baseColorFactor") ? source.GetColor("baseColorFactor") : Color.white;
            var material = new Material(shader)
            {
                name = "RC_BirdHouse_" + source.name,
                color = color
            };

            if (baseTexture != null)
            {
                material.mainTexture = baseTexture;
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", baseTexture);
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", baseTexture);
            }
            else
            {
                Plugin.Error($"Bird house material '{source.name}' had no base color texture.");
            }

            if (normalTexture != null && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normalTexture);
                if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1f);
            }

            // The imported model uses glTF's metallic/roughness workflow, while Valheim's piece shader
            // expects its own maps. Keep the wood readable and avoid the source's default white specular.
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.2f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
            if (material.HasProperty("_AddSnow")) material.SetInt("_AddSnow", 0);
            if (material.HasProperty("_AddRain")) material.SetFloat("_AddRain", 0f);
            if (material.HasProperty("_ValueNoise")) material.SetFloat("_ValueNoise", 0f);
            if (material.HasProperty("_ValueNoiseVertex")) material.SetFloat("_ValueNoiseVertex", 0f);
            if (material.HasProperty("_NoiseTex")) material.SetTexture("_NoiseTex", Texture2D.blackTexture);
            return material;
        }

        private static Texture GetTexture(Material material, string property)
        {
            return material.HasProperty(property) ? material.GetTexture(property) : null;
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
