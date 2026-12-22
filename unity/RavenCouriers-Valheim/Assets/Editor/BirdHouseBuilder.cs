using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RavenCouriers.EditorTools
{
    // Builds the RC_Coop bird house visual: prefab, 256x256 build-menu icon, and one AssetBundle.
    // Run in batch mode with -executeMethod RavenCouriers.EditorTools.BirdHouseBuilder.BuildFromBatch.
    public static class BirdHouseBuilder
    {
        private const string ModelPath = "Assets/RavenCouriers/BirdHouse/bird_house.glb";
        private const string PrefabPath = "Assets/RavenCouriers/BirdHouse/RC_BirdHouse_Visual.prefab";
        private const string IconPath = "Assets/RavenCouriers/BirdHouse/RC_BirdHouse_Icon.png";
        private const string BundleName = "ravencouriers_birdhouse";
        private const string BundleOutput = "Builds/ravencouriers";
        private const int IconSize = 256;
        // Base height for the bird house. The plugin applies the raven-sized 2x scale at runtime.
        private const float TargetHeightMetres = 1.2f;

        public static void BuildFromBatch()
        {
            try
            {
                BuildPrefab();
                BuildIcon();
                BuildBundle();
                Debug.Log("[BirdHouse] Build finished.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[BirdHouse] Build failed: " + e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("RavenCouriers/Build Bird House Bundle")]
        public static void BuildFromMenu()
        {
            BuildFromBatch();
        }

        private static void BuildPrefab()
        {
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null) throw new FileNotFoundException("glTFast did not produce a GameObject for " + ModelPath);

            var root = new GameObject("RC_BirdHouse_Visual");
            var model = UnityEngine.Object.Instantiate(source);
            model.name = "VisualModel";
            model.transform.SetParent(root.transform, false);

            // Put the model's bottom-centre at the root origin, as the placement-ghost guide requires.
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("The bird house model has no renderers.");
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            Vector3 bottomCentre = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.position -= bottomCentre;

            Bounds fitted = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { fitted = r.bounds; first = false; }
                else fitted.Encapsulate(r.bounds);
            }
            Debug.Log($"[BirdHouse] Model size after centring: {fitted.size}");

            // The source model is about 5 m tall, far larger than a bee's nest. Scale the visual root (the
            // guide's preferred place for a whole-prefab scale). Scaling about the origin keeps the bottom-centre at 0.
            float scale = TargetHeightMetres / fitted.size.y;
            root.transform.localScale = Vector3.one * scale;
            Debug.Log($"[BirdHouse] Root scale {scale:F4} gives height {TargetHeightMetres} m.");

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null) throw new InvalidOperationException("Could not save " + PrefabPath);

            AssetImporter importer = AssetImporter.GetAtPath(PrefabPath);
            importer.assetBundleName = BundleName;
            importer.SaveAndReimport();
        }

        private static void BuildIcon()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new FileNotFoundException("Prefab missing: " + PrefabPath);

            // Batch mode has an untitled default scene that cannot take an additive scene, so replace it.
            Scene previewScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var previewRoot = new GameObject("RC_BirdHouse_Icon_Preview");
            SceneManager.MoveGameObjectToScene(previewRoot, previewScene);
            GameObject model = UnityEngine.Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, previewScene);
            model.transform.SetParent(previewRoot.transform, true);

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            Vector3 target = bounds.center;

            var cameraObject = new GameObject("RC_BirdHouse_Icon_Camera");
            SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
            Camera cam = cameraObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(bounds.extents.magnitude * 1.05f, 0.5f);
            cam.transform.position = target + new Vector3(-4.5f, 3.2f, 6.5f);
            cam.transform.LookAt(target);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 1000f;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            var keyLight = new GameObject("Key");
            SceneManager.MoveGameObjectToScene(keyLight, previewScene);
            keyLight.transform.rotation = Quaternion.Euler(35f, -35f, 0f);
            Light key = keyLight.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.25f;
            key.color = new Color(1f, 0.91f, 0.78f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.35f);

            RenderTexture rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            // glTFast's glTF/PbrMetallicRoughness shader draws nothing in the built-in pipeline, so the icon
            // came out blank. For the icon only, render with the standard shader and the same base texture.
            // The preview instance is discarded, so the saved prefab and bundle keep their own materials.
            foreach (Renderer r in renderers)
            {
                Material source = r.sharedMaterial;
                Texture baseTexture = null;
                if (source != null)
                {
                    baseTexture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.mainTexture;
                }
                var iconMaterial = new Material(Shader.Find("Standard")) { color = Color.white };
                if (baseTexture != null) iconMaterial.mainTexture = baseTexture;
                r.sharedMaterial = iconMaterial;
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            cam.Render();

            var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", IconPath), tex.EncodeToPNG());

            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Icon importer missing: " + IconPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.assetBundleName = BundleName;
            importer.SaveAndReimport();
        }

        private static void BuildBundle()
        {
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", BundleOutput));
            Directory.CreateDirectory(output);
            AssetDatabase.RemoveUnusedAssetBundleNames();
            AssetDatabase.SaveAssets();
            AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
                output, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
            if (manifest == null) throw new InvalidOperationException("AssetBundle build returned no manifest.");
            Debug.Log("[BirdHouse] Bundle written to " + output);
        }
    }
}
