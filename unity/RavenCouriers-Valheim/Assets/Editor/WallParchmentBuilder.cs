using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RavenCouriers.EditorTools
{
    // Builds the RC_WallParchment visual: prefab (Parchment_2 only, flames/smoke stripped),
    // 256x256 build-menu icon, and one AssetBundle (ravencouriers_parchment).
    // Run in batch mode with -executeMethod RavenCouriers.EditorTools.WallParchmentBuilder.BuildFromBatch.
    public static class WallParchmentBuilder
    {
        private const string ModelPath = "Assets/RavenCouriers/WallParchment/parchment1-wall.glb";
        private const string TargetNodeName = "Parchment_2";
        private const string MeshPath = "Assets/RavenCouriers/WallParchment/RC_WallParchment_Mesh.asset";
        private const string PrefabPath = "Assets/RavenCouriers/WallParchment/RC_WallParchment_Visual.prefab";
        private const string SourceIconPath = "Assets/RavenCouriers/WallParchment/new-parchment.png";
        private const string IconPath = "Assets/RavenCouriers/WallParchment/RC_WallParchment_Icon.png";
        private const string BundleName = "ravencouriers_parchment";
        private const string BundleOutput = "Builds/ravencouriers";
        private const int IconSize = 256;
        private const float TargetHeightMetres = 0.70f;

        public static void BuildFromBatch()
        {
            try
            {
                BuildPrefab();
                BuildIcon();
                BuildBundle();
                Debug.Log("[WallParchment] Build finished.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[WallParchment] Build failed: " + e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("RavenCouriers/Build Wall Parchment Bundle")]
        public static void BuildFromMenu()
        {
            BuildFromBatch();
        }

        private static void BuildPrefab()
        {
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null) throw new FileNotFoundException("glTFast did not produce a GameObject for " + ModelPath);

            GameObject tempInstance = UnityEngine.Object.Instantiate(source);
            Transform parchmentNode = FindChildRecursive(tempInstance.transform, TargetNodeName);
            if (parchmentNode == null)
            {
                UnityEngine.Object.DestroyImmediate(tempInstance);
                throw new InvalidOperationException($"Could not find '{TargetNodeName}' inside '{ModelPath}'.");
            }

            // Detach only Parchment_2 with its imported world transform intact, then discard all flame/smoke siblings.
            var root = new GameObject("RC_WallParchment_Visual");
            var modelPivot = new GameObject("VisualModel");
            modelPivot.transform.SetParent(root.transform, false);
            parchmentNode.SetParent(modelPivot.transform, true);
            UnityEngine.Object.DestroyImmediate(tempInstance);

            VerifyNoFlameOrSmoke(root);

            // In glTFast's imported space, the flat sheet plane sits at min.z (0) and the scroll ends curl toward +Z.
            // Rotate 180 deg around Y so the flat back rests against the wall (max.z = 0) and the curled front faces -Z.
            modelPivot.transform.Rotate(0f, 180f, 0f, Space.World);
            Bounds initial = ComputeBounds(modelPivot);
            Debug.Log($"[WallParchment] Raw Parchment_2 bounds (front=-Z): center={initial.center}, size={initial.size}, min={initial.min}, max={initial.max}");

            if (initial.size.y <= 0.0001f) throw new InvalidOperationException("Parchment_2 height is degenerate.");

            // Bake double-sided mesh geometry (both front and back faces with opposing normals) so the single-sided
            // Sketchfab sheet renders and lights properly on both the flat face and curled ends in Unity and Valheim.
            BakeDoubleSidedMeshes(root);

            float scale = TargetHeightMetres / initial.size.y;
            modelPivot.transform.localScale *= scale;

            Bounds scaled = ComputeBounds(modelPivot);
            Vector3 shift = new Vector3(-scaled.center.x, -scaled.center.y, -scaled.max.z);
            modelPivot.transform.position += shift;

            Bounds finalBounds = ComputeBounds(modelPivot);
            Debug.Log($"[WallParchment] Final bounds: center={finalBounds.center}, size={finalBounds.size}, min={finalBounds.min}, max={finalBounds.max}");

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null) throw new InvalidOperationException("Could not save " + PrefabPath);

            AssetImporter importer = AssetImporter.GetAtPath(PrefabPath);
            importer.assetBundleName = BundleName;
            importer.SaveAndReimport();
        }

        private static void BakeDoubleSidedMeshes(GameObject root)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MeshPath));
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int f = 0; f < filters.Length; f++)
            {
                Mesh src = filters[f].sharedMesh;
                if (src == null) continue;

                int vCount = src.vertexCount;
                Vector3[] srcVerts = src.vertices;
                Vector3[] srcNormals = src.normals;
                Vector2[] srcUv = src.uv;
                Vector4[] srcTangents = src.tangents;

                var dstVerts = new Vector3[vCount * 2];
                Array.Copy(srcVerts, 0, dstVerts, 0, vCount);
                Array.Copy(srcVerts, 0, dstVerts, vCount, vCount);

                var dstNormals = new Vector3[vCount * 2];
                if (srcNormals != null && srcNormals.Length == vCount)
                {
                    Array.Copy(srcNormals, 0, dstNormals, 0, vCount);
                    for (int i = 0; i < vCount; i++) dstNormals[vCount + i] = -srcNormals[i];
                }

                Vector2[] dstUv = null;
                if (srcUv != null && srcUv.Length == vCount)
                {
                    dstUv = new Vector2[vCount * 2];
                    Array.Copy(srcUv, 0, dstUv, 0, vCount);
                    Array.Copy(srcUv, 0, dstUv, vCount, vCount);
                }

                Vector4[] dstTangents = null;
                if (srcTangents != null && srcTangents.Length == vCount)
                {
                    dstTangents = new Vector4[vCount * 2];
                    Array.Copy(srcTangents, 0, dstTangents, 0, vCount);
                    for (int i = 0; i < vCount; i++)
                    {
                        Vector4 t = srcTangents[i];
                        dstTangents[vCount + i] = new Vector4(t.x, t.y, t.z, -t.w);
                    }
                }

                var baked = new Mesh
                {
                    name = src.name + "_DoubleSided",
                    indexFormat = dstVerts.Length > 65535
                        ? IndexFormat.UInt32
                        : IndexFormat.UInt16,
                    vertices = dstVerts,
                    normals = dstNormals
                };
                if (dstUv != null) baked.uv = dstUv;
                if (dstTangents != null) baked.tangents = dstTangents;

                baked.subMeshCount = src.subMeshCount;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    int[] tris = src.GetTriangles(s);
                    var dblTris = new int[tris.Length * 2];
                    Array.Copy(tris, 0, dblTris, 0, tris.Length);
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        dblTris[tris.Length + t] = tris[t] + vCount;
                        dblTris[tris.Length + t + 1] = tris[t + 2] + vCount;
                        dblTris[tris.Length + t + 2] = tris[t + 1] + vCount;
                    }
                    baked.SetTriangles(dblTris, s);
                }

                if (srcNormals == null || srcNormals.Length != vCount) baked.RecalculateNormals();
                baked.RecalculateBounds();

                string path = f == 0 ? MeshPath : Path.ChangeExtension(MeshPath, null) + "_" + f + ".asset";
                AssetDatabase.CreateAsset(baked, path);
                filters[f].sharedMesh = baked;
            }
            AssetDatabase.SaveAssets();
        }

        private static void VerifyNoFlameOrSmoke(GameObject root)
        {
            ParticleSystem[] particles = root.GetComponentsInChildren<ParticleSystem>(true);
            if (particles.Length > 0)
            {
                throw new InvalidOperationException($"Unexpected ParticleSystem count ({particles.Length}) in stripped parchment.");
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                throw new InvalidOperationException("Stripped parchment has zero renderers.");
            }

            foreach (Renderer r in renderers)
            {
                if (IsForbiddenName(r.gameObject.name))
                {
                    throw new InvalidOperationException($"Forbidden renderer node survived stripping: {r.gameObject.name}");
                }

                foreach (Material m in r.sharedMaterials)
                {
                    if (m != null && IsForbiddenName(m.name))
                    {
                        throw new InvalidOperationException($"Forbidden material survived stripping: {m.name}");
                    }
                }
            }
        }

        private static bool IsForbiddenName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Smoke", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static Bounds ComputeBounds(GameObject target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("No renderers found when computing bounds.");
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void BuildIcon()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string sourceFullPath = Path.Combine(projectRoot, SourceIconPath);
            string iconFullPath = Path.Combine(projectRoot, IconPath);

            if (File.Exists(iconFullPath))
            {
                Debug.Log("[WallParchment] Using existing authored icon at " + IconPath);
            }
            else if (File.Exists(sourceFullPath))
            {
                byte[] bytes = File.ReadAllBytes(sourceFullPath);
                var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                srcTex.LoadImage(bytes);
                RenderTexture rt = RenderTexture.GetTemporary(IconSize, IconSize, 0, RenderTextureFormat.ARGB32);
                srcTex.filterMode = FilterMode.Bilinear;
                Graphics.Blit(srcTex, rt);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var scaledTex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                scaledTex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
                scaledTex.Apply();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(iconFullPath, scaledTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(srcTex);
                UnityEngine.Object.DestroyImmediate(scaledTex);
            }
            else
            {
                RenderFallbackIcon(iconFullPath);
            }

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

        private static void RenderFallbackIcon(string iconFullPath)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new FileNotFoundException("Prefab missing: " + PrefabPath);

            Scene previewScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var previewRoot = new GameObject("RC_WallParchment_Icon_Preview");
            SceneManager.MoveGameObjectToScene(previewRoot, previewScene);
            GameObject model = UnityEngine.Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, previewScene);
            model.transform.SetParent(previewRoot.transform, true);

            Bounds bounds = ComputeBounds(model);
            Vector3 target = bounds.center;

            var cameraObject = new GameObject("RC_WallParchment_Icon_Camera");
            SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
            Camera cam = cameraObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x) * 1.18f;
            cam.transform.position = target + new Vector3(-0.75f, 0.25f, -2.5f);
            cam.transform.LookAt(target);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            var keyLight = new GameObject("Key");
            SceneManager.MoveGameObjectToScene(keyLight, previewScene);
            keyLight.transform.rotation = Quaternion.Euler(32f, 38f, 0f);
            Light key = keyLight.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 0.58f;
            key.color = new Color(1f, 0.96f, 0.90f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.21f, 0.19f);

            RenderTexture rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;

            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material source = r.sharedMaterial;
                Texture baseTexture = null;
                if (source != null)
                {
                    if (source.HasProperty("baseColorTexture")) baseTexture = source.GetTexture("baseColorTexture");
                    if (baseTexture == null && source.HasProperty("_BaseMap")) baseTexture = source.GetTexture("_BaseMap");
                    if (baseTexture == null) baseTexture = source.mainTexture;
                }

                var iconMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.88f, 0.85f, 0.80f, 1f) };
                if (iconMaterial.HasProperty("_Metallic")) iconMaterial.SetFloat("_Metallic", 0f);
                if (iconMaterial.HasProperty("_Glossiness")) iconMaterial.SetFloat("_Glossiness", 0.05f);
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
            File.WriteAllBytes(iconFullPath, tex.EncodeToPNG());

            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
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
            Debug.Log("[WallParchment] Bundle written to " + output);
        }
    }
}
