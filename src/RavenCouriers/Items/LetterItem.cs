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
    // RC_Letter is non-stackable so each item can carry its own text in m_customData.
    internal static class LetterItem
    {
        internal const string PrefabName = "RC_Letter";
        internal const string NameToken = "$item_rc_letter";
        internal const string DescriptionToken = "$item_rc_letter_desc";
        internal const string TextKey = "rc_letter_text";
        internal const string SealedKey = "rc_letter_sealed";
        internal const string SignerKey = "rc_letter_signer";
        internal const string SealColorKey = "rc_letter_seal_color";
        internal const string SealEmblemKey = "rc_letter_seal_emblem";
        internal const int MaxCharacters = 2000;

        private const string BasePrefabName = "Feathers";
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
                    Plugin.Error($"RC_Letter: base prefab '{BasePrefabName}' is not in the vanilla prefab cache.");
                    return;
                }
                CustomLocalization localization = LocalizationManager.Instance.GetLocalization();
                localization.AddTranslation("English", NameToken, "Letter");
                localization.AddTranslation("English", DescriptionToken,
                    "A written message for a raven to carry. Right-click to open it.");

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
                        new RequirementConfig { Item = "Wood", Amount = 1 },
                        new RequirementConfig { Item = "Feathers", Amount = 1 }
                    }
                };

                var item = new CustomItem(PrefabName, BasePrefabName, config);
                if (!ItemManager.Instance.AddItem(item))
                {
                    Plugin.Error("RC_Letter: ItemManager rejected the letter item.");
                    return;
                }

                _registered = true;
                ApplyWorldVisual(item.ItemPrefab);
                Plugin.Info("RC_Letter registered with an inventory recipe: 1 Wood + 1 Feathers.");
            }
            catch (Exception ex)
            {
                Plugin.Error("RC_Letter registration failed: " + ex);
            }
        }

        internal static bool IsLetter(ItemDrop.ItemData item)
        {
            if (item == null) return false;
            if (item.m_shared != null && item.m_shared.m_name == NameToken) return true;

            GameObject prefab = item.m_dropPrefab;
            return prefab != null && (prefab.name == PrefabName || prefab.name == PrefabName + "(Clone)");
        }

        internal static string GetText(ItemDrop.ItemData item)
        {
            if (item?.m_customData != null && item.m_customData.TryGetValue(TextKey, out string text))
            {
                return text ?? "";
            }
            return "";
        }

        internal static void SetText(ItemDrop.ItemData item, string text)
        {
            if (item == null) return;

            // Copy before changing so two item instances can never share one mutable dictionary.
            var customData = item.m_customData != null
                ? new Dictionary<string, string>(item.m_customData)
                : new Dictionary<string, string>();
            customData[TextKey] = text ?? "";
            item.m_customData = customData;
        }

        internal static bool IsSealed(ItemDrop.ItemData item)
        {
            return item?.m_customData != null
                && item.m_customData.TryGetValue(SealedKey, out string sealedValue)
                && sealedValue == "1";
        }

        internal static string GetSealColorId(ItemDrop.ItemData item)
        {
            if (item?.m_customData != null && item.m_customData.TryGetValue(SealColorKey, out string colorId))
            {
                return WaxSealCatalog.NormalizeColorId(colorId);
            }
            return WaxSealCatalog.DefaultColorId;
        }

        internal static void SetSealColorId(ItemDrop.ItemData item, string colorId)
        {
            if (item == null || IsSealed(item)) return;
            var customData = item.m_customData != null
                ? new Dictionary<string, string>(item.m_customData)
                : new Dictionary<string, string>();
            customData[SealColorKey] = WaxSealCatalog.NormalizeColorId(colorId);
            item.m_customData = customData;
        }

        internal static string GetSealEmblemId(ItemDrop.ItemData item)
        {
            if (item?.m_customData != null && item.m_customData.TryGetValue(SealEmblemKey, out string emblemId))
            {
                return WaxSealCatalog.NormalizeEmblemId(emblemId);
            }
            return WaxSealCatalog.DefaultEmblemId;
        }

        internal static void SetSealEmblemId(ItemDrop.ItemData item, string emblemId)
        {
            if (item == null || IsSealed(item)) return;
            var customData = item.m_customData != null
                ? new Dictionary<string, string>(item.m_customData)
                : new Dictionary<string, string>();
            customData[SealEmblemKey] = WaxSealCatalog.NormalizeEmblemId(emblemId);
            item.m_customData = customData;
        }

        // Sealing is one-way: it records the signer, wax color, emblem, and locks the letter in one custom-data copy.
        internal static bool Seal(ItemDrop.ItemData item, string signerName, string colorId = null, string emblemId = null)
        {
            if (item == null || IsSealed(item) || string.IsNullOrWhiteSpace(signerName)) return false;

            string resolvedColor = WaxSealCatalog.NormalizeColorId(colorId ?? GetSealColorId(item));
            string resolvedEmblem = WaxSealCatalog.NormalizeEmblemId(emblemId ?? GetSealEmblemId(item));

            var customData = item.m_customData != null
                ? new Dictionary<string, string>(item.m_customData)
                : new Dictionary<string, string>();
            customData[SignerKey] = signerName.Trim();
            customData[SealColorKey] = resolvedColor;
            customData[SealEmblemKey] = resolvedEmblem;
            customData[SealedKey] = "1";
            item.m_customData = customData;
            return true;
        }

        internal static string GetSigner(ItemDrop.ItemData item)
        {
            if (item?.m_customData != null && item.m_customData.TryGetValue(SignerKey, out string signer))
            {
                return signer ?? "";
            }
            return "";
        }

        internal static string SignatureLine(ItemDrop.ItemData item)
        {
            string signer = GetSigner(item);
            return string.IsNullOrWhiteSpace(signer) ? "" : signer;
        }

        // Future dispatch code must use this check so an unsigned draft can never leave as a letter.
        internal static bool CanSend(ItemDrop.ItemData item) => IsLetter(item) && IsSealed(item);

        internal static void SetSealed(ItemDrop.ItemData item, bool sealedLetter)
        {
            if (item == null) return;

            var customData = item.m_customData != null
                ? new Dictionary<string, string>(item.m_customData)
                : new Dictionary<string, string>();
            customData[SealedKey] = sealedLetter ? "1" : "0";
            item.m_customData = customData;
        }

        internal static bool GiveTo(Player player, string text)
        {
            if (player == null || ObjectDB.instance == null) return false;

            GameObject prefab = ObjectDB.instance.GetItemPrefab(PrefabName);
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null)
            {
                Plugin.Error("RC_Letter prefab is not available in ObjectDB yet.");
                return false;
            }

            ItemDrop.ItemData item = drop.m_itemData.Clone();
            item.m_stack = 1;
            item.m_dropPrefab = prefab;
            item.m_customData = new Dictionary<string, string>();
            SetText(item, text ?? "");
            return player.GetInventory().AddItem(item);
        }

        // Replace the feather drop with a small parchment card using the same artwork as the icon.
        private static void ApplyWorldVisual(GameObject itemPrefab)
        {
            if (itemPrefab == null)
            {
                Plugin.Error("RC_Letter world visual could not be applied because the item prefab is missing.");
                return;
            }
            if (_iconTexture == null)
            {
                Plugin.Error("RC_Letter world visual could not be applied because the icon texture is missing.");
                return;
            }

            Material material = CreateWorldMaterial();
            if (material == null) return;

            foreach (Renderer renderer in itemPrefab.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            Transform existing = itemPrefab.transform.Find("RC_Letter_WorldVisual");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
            visual.name = "RC_Letter_WorldVisual";
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(itemPrefab.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            visual.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);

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
                Plugin.Error("RC_Letter world visual has no usable Valheim material.");
                return null;
            }

            var material = new Material(shader)
            {
                name = "RC_Letter_WorldMaterial",
                color = Color.white,
                mainTexture = _iconTexture
            };
            material.mainTextureScale = Vector2.one;
            material.mainTextureOffset = Vector2.zero;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", _iconTexture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", _iconTexture);
            return material;
        }

        private const string ValheimShader = "Custom/Piece";

        // Owner-provided parchment artwork, embedded so the item icon needs no external file.
        private static Sprite LoadIcon()
        {
            const string resourceName = "RavenCouriers.ParchmentLetter.png";
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        Plugin.Error("RC_Letter icon resource is missing; using the generated fallback icon.");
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
                            Plugin.Error("RC_Letter icon PNG could not be decoded; using the generated fallback icon.");
                            return CreateIcon();
                        }

                        Sprite sprite = Sprite.Create(
                            texture,
                            new Rect(0, 0, texture.width, texture.height),
                            new Vector2(0.5f, 0.5f),
                            100f);
                        sprite.name = "RC_Letter_Icon";
                        sprite.hideFlags = HideFlags.HideAndDontSave;
                        _iconTexture = texture;
                        Plugin.Info("RC_Letter custom parchment icon loaded.");
                        return sprite;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Error("RC_Letter icon load failed: " + ex);
                return CreateIcon();
            }
        }

        // A small parchment-and-seal inventory icon, generated once at registration.
        private static Sprite CreateIcon()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            var random = new System.Random(4107);
            var paper = new Color32(222, 201, 153, 255);
            var paperLight = new Color32(236, 219, 173, 255);
            var edge = new Color32(73, 53, 32, 255);
            var ink = new Color32(74, 57, 38, 255);
            var wax = new Color32(120, 42, 34, 255);
            var waxDark = new Color32(75, 25, 22, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = x >= 24 && x < 104 && y >= 10 && y < 118;
                    if (!inside)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool border = x < 28 || x >= 100 || y < 14 || y >= 114;
                    int noise = random.Next(-7, 8);
                    Color32 baseColor = ((x + y) % 17 == 0) ? paperLight : paper;
                    pixels[y * size + x] = border
                        ? edge
                        : new Color32(
                            ClampByte(baseColor.r + noise),
                            ClampByte(baseColor.g + noise),
                            ClampByte(baseColor.b + noise),
                            255);
                }
            }

            for (int line = 0; line < 4; line++)
            {
                int y = 86 - line * 11;
                int endX = line == 3 ? 75 : 91;
                for (int x = 37; x < endX; x++)
                {
                    for (int thickness = 0; thickness < 2; thickness++)
                    {
                        int py = y + thickness;
                        pixels[py * size + x] = ink;
                    }
                }
            }

            const int sealX = 88;
            const int sealY = 29;
            const int radius = 16;
            for (int y = sealY - radius; y <= sealY + radius; y++)
            {
                for (int x = sealX - radius; x <= sealX + radius; x++)
                {
                    int dx = x - sealX;
                    int dy = y - sealY;
                    int distance = dx * dx + dy * dy;
                    if (distance > radius * radius) continue;
                    pixels[y * size + x] = distance > (radius - 3) * (radius - 3) ? waxDark : wax;
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _iconTexture = texture;

            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static byte ClampByte(int value)
        {
            return (byte)Mathf.Clamp(value, 0, 255);
        }
    }
}