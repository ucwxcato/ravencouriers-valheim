using System.IO;
using System.Reflection;
using UnityEngine;

namespace RavenCouriers.Pieces
{
    // Loads the wall parchment AssetBundle (stripped Parchment_2 visual + 256x256 build icon)
    // and converts its imported glTF material to Valheim's piece shader, matching BirdHouseVisual.
    internal static class ParchmentVisual
    {
        internal const string BundleResource = "ravencouriers_parchment";
        internal const string VisualName = "RC_WallParchment_Visual";
        internal const string IconName = "RC_WallParchment_Icon";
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

        // Hide the vanilla sign board and text, then mount the stripped Parchment_2 prefab.
        internal static void Apply(GameObject pieceRoot, GameObject visualPrefab)
        {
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
            visual.name = "RC_WallParchment_Visual_Instance";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            Shader shader = Shader.Find(ValheimShader);
            if (shader == null)
            {
                // Valheim's piece shader may not be findable this early. Reuse the vanilla sign's own shader.
                shader = FindShaderOn(pieceRoot);
                if (shader != null)
                {
                    Plugin.Info($"Shader.Find('{ValheimShader}') failed; wall parchment uses vanilla shader '{shader.name}'.");
                }
            }
            if (shader == null)
            {
                Plugin.Error($"Valheim shader '{ValheimShader}' was not found. The wall parchment cannot use its imported glTF material.");
                return;
            }
            Plugin.Info($"Wall parchment visual using shader '{shader.name}'.");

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

            Plugin.Info($"Wall parchment material '{source.name}': sourceShader='{source.shader?.name}', base='{baseTexture?.name}', normal='{normalTexture?.name}'.");

            Color color = source.HasProperty("baseColorFactor") ? source.GetColor("baseColorFactor") : Color.white;
            var material = new Material(shader)
            {
                name = "RC_WallParchment_" + source.name,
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
                Plugin.Error($"Wall parchment material '{source.name}' had no base color texture.");
            }

            if (normalTexture != null && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normalTexture);
                if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1f);
            }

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

        private static Shader FindShaderOn(GameObject root)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && material.shader != null) return material.shader;
                }
            }
            return null;
        }

        private static Texture GetTexture(Material material, string property)
        {
            return material.HasProperty(property) ? material.GetTexture(property) : null;
        }

        private static bool TryLoadBundle()
        {
            if (_bundle != null) return true;

            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundleResource))
            {
                if (stream == null)
                {
                    Plugin.Error($"Wall parchment bundle resource '{BundleResource}' is missing from the DLL.");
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
                Plugin.Error("AssetBundle.LoadFromMemory returned null for the wall parchment bundle.");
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
            Plugin.Error($"Wall parchment bundle has no {typeof(T).Name} named '{name}'.");
            return null;
        }
    }
}
