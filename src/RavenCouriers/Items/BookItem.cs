using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace RavenCouriers.Items
{
    // RC_Book is non-stackable so each copy keeps its own title, pages, and binding.
    internal static class BookItem
    {
        internal const string PrefabName = "RC_Book";
        internal const string NameToken = "$item_rc_book";
        internal const string DescriptionToken = "$item_rc_book_desc";

        private const string BasePrefabName = "Feathers";
        private const string ValheimShader = "Custom/Piece";
        private static bool _registered;
        private static Texture2D _iconTexture;

        internal static void Register()
        {
            PrefabManager.OnVanillaPrefabsAvailable += RegisterWhenReady;
        }

        private static void RegisterWhenReady()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterWhenReady;
            if (_registered) return;

            try
            {
                if (PrefabManager.Cache.GetPrefab<GameObject>(BasePrefabName) == null)
                {
                    Plugin.Error($"RC_Book: base prefab '{BasePrefabName}' is not in the vanilla prefab cache.");
                    return;
                }

                CustomLocalization localization = LocalizationManager.Instance.GetLocalization();
                localization.AddTranslation("English", NameToken, "Book");
                localization.AddTranslation("English", DescriptionToken,
                    "A bound collection of pages for a raven to carry. Right-click to read or write.");

                var config = new ItemConfig
                {
                    Name = NameToken,
                    Description = DescriptionToken,
                    Icon = LoadIcon(),
                    StackSize = 1,
                    Amount = 1,
                    Enabled = true,
                    Requirements = new[]
                    {
                        new RequirementConfig { Item = "LeatherScraps", Amount = 2 },
                        new RequirementConfig { Item = "Wood", Amount = 2 },
                        new RequirementConfig { Item = "Resin", Amount = 1 }
                    }
                };

                var item = new CustomItem(PrefabName, BasePrefabName, config);
                if (!ItemManager.Instance.AddItem(item))
                {
                    Plugin.Error("RC_Book: ItemManager rejected the book item.");
                    return;
                }

                _registered = true;
                ApplyWorldVisual(item.ItemPrefab);
                Plugin.Info("RC_Book registered with an inventory recipe: 2 LeatherScraps + 2 Wood + 1 Resin.");
            }
            catch (Exception ex)
            {
                Plugin.Error("RC_Book registration failed: " + ex);
            }
        }

        internal static bool IsBook(ItemDrop.ItemData item)
        {
            if (item == null) return false;
            if (item.m_shared != null && item.m_shared.m_name == NameToken) return true;

            GameObject prefab = item.m_dropPrefab;
            return prefab != null && (prefab.name == PrefabName || prefab.name == PrefabName + "(Clone)");
        }

        internal static BookDocument ReadDocument(ItemDrop.ItemData item)
        {
            return BookDocument.FromCustomData(item?.m_customData);
        }

        internal static void WriteDocument(ItemDrop.ItemData item, BookDocument book)
        {
            if (item == null || book == null) return;

            // Copy first so item instances never share a mutable dictionary, and preserve
            // flight keys while replacing only the book's own keys.
            var customData = item.m_customData != null
                ? new Dictionary<string, string>(item.m_customData)
                : new Dictionary<string, string>();
            book.WriteTo(customData);
            item.m_customData = customData;
        }

        internal static string GetTitle(ItemDrop.ItemData item)
        {
            if (!IsBook(item)) return "";
            return ReadDocument(item).Title;
        }

        internal static string DisplayTitle(ItemDrop.ItemData item)
        {
            string title = GetTitle(item);
            return string.IsNullOrWhiteSpace(title) ? "Book" : title;
        }

        internal static bool IsBound(ItemDrop.ItemData item)
        {
            return IsBook(item) && ReadDocument(item).IsBound;
        }

        internal static bool CanSend(ItemDrop.ItemData item)
        {
            if (!IsBook(item)) return false;
            bool requireBound = Plugin.RequireBoundBookToSend == null || Plugin.RequireBoundBookToSend.Value;
            return !requireBound || ReadDocument(item).IsBound;
        }

        internal static bool GiveTo(Player player, string title = null, IEnumerable<string> pages = null)
        {
            if (player == null || ObjectDB.instance == null) return false;

            GameObject prefab = ObjectDB.instance.GetItemPrefab(PrefabName);
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null)
            {
                Plugin.Error("RC_Book prefab is not available in ObjectDB yet.");
                return false;
            }

            ItemDrop.ItemData item = drop.m_itemData.Clone();
            item.m_stack = 1;
            item.m_dropPrefab = prefab;
            item.m_customData = new Dictionary<string, string>();

            var book = new BookDocument();
            if (!string.IsNullOrEmpty(title)) book.SetTitle(title);
            if (pages != null)
            {
                int index = 0;
                foreach (string page in pages)
                {
                    if (index >= BookDocument.MaxPages) break;
                    if (index > 0) book.AddPage();
                    book.SetPage(index, page);
                    index++;
                }
            }
            WriteDocument(item, book);
            return player.GetInventory().AddItem(item);
        }

        // Replace the feather drop with the same open-book artwork used by the inventory icon.
        private static void ApplyWorldVisual(GameObject itemPrefab)
        {
            if (itemPrefab == null)
            {
                Plugin.Error("RC_Book world visual could not be applied because the item prefab is missing.");
                return;
            }
            if (_iconTexture == null)
            {
                Plugin.Error("RC_Book world visual could not be applied because the book texture is missing.");
                return;
            }

            Material material = CreateWorldMaterial();
            if (material == null) return;

            foreach (Renderer renderer in itemPrefab.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            Transform existing = itemPrefab.transform.Find("RC_Book_WorldVisual");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
            visual.name = "RC_Book_WorldVisual";
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(itemPrefab.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            visual.transform.localScale = new Vector3(0.68f, 0.68f, 0.68f);

            MeshRenderer visualRenderer = visual.GetComponent<MeshRenderer>();
            visualRenderer.sharedMaterial = material;
            visualRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            visualRenderer.receiveShadows = true;
        }

        private static Material CreateWorldMaterial()
        {
            Material baseMaterial = null;
            GameObject basePrefab = PrefabManager.Cache.GetPrefab<GameObject>(BasePrefabName);
            if (basePrefab != null)
            {
                foreach (Renderer renderer in basePrefab.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material candidate in renderer.sharedMaterials)
                    {
                        if (candidate != null)
                        {
                            baseMaterial = candidate;
                            break;
                        }
                    }
                    if (baseMaterial != null) break;
                }
            }

            Shader shader = baseMaterial != null ? baseMaterial.shader : Shader.Find(ValheimShader);
            if (shader == null)
            {
                Plugin.Error("RC_Book world visual has no usable Valheim material.");
                return null;
            }

            var material = new Material(shader)
            {
                name = "RC_Book_WorldMaterial",
                color = Color.white,
                mainTexture = _iconTexture
            };
            material.mainTextureScale = Vector2.one;
            material.mainTextureOffset = Vector2.zero;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", _iconTexture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", _iconTexture);
            if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", 0.05f);
            return material;
        }

        private static Sprite LoadIcon()
        {
            const string resourceName = "RavenCouriers.Book1.png";
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        Plugin.Error("RC_Book icon resource is missing; using the generated fallback icon.");
                        return CreateIcon();
                    }

                    using (var buffer = new MemoryStream())
                    {
                        stream.CopyTo(buffer);
                        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                        {
                            filterMode = FilterMode.Bilinear,
                            wrapMode = TextureWrapMode.Clamp,
                            hideFlags = HideFlags.HideAndDontSave
                        };
                        if (!ImageConversion.LoadImage(texture, buffer.ToArray()))
                        {
                            UnityEngine.Object.Destroy(texture);
                            Plugin.Error("RC_Book icon PNG could not be decoded; using the generated fallback icon.");
                            return CreateIcon();
                        }

                        Sprite sprite = Sprite.Create(
                            texture,
                            new Rect(0, 0, texture.width, texture.height),
                            new Vector2(0.5f, 0.5f),
                            100f);
                        sprite.name = "RC_Book_Icon";
                        sprite.hideFlags = HideFlags.HideAndDontSave;
                        _iconTexture = texture;
                        Plugin.Info("RC_Book custom book icon loaded.");
                        return sprite;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Error("RC_Book icon load failed: " + ex);
                return CreateIcon();
            }
        }

        // A simple closed-book fallback matching the owner-provided artwork's silhouette.
        private static Sprite CreateIcon()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            var cover = new Color32(87, 48, 30, 255);
            var coverDark = new Color32(46, 26, 18, 255);
            var pages = new Color32(222, 201, 153, 255);
            var gold = new Color32(190, 144, 55, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = x >= 20 && x < 108 && y >= 10 && y < 118;
                    if (!inside)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool spine = x < 33;
                    bool pageEdge = x >= 96 && y >= 17 && y < 111;
                    bool border = x < 24 || x >= 104 || y < 14 || y >= 114;
                    pixels[y * size + x] = border ? coverDark : spine ? cover : pageEdge ? pages : cover;
                    if (x >= 38 && x < 91 && (y == 28 || y == 92)) pixels[y * size + x] = gold;
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _iconTexture = texture;

            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}