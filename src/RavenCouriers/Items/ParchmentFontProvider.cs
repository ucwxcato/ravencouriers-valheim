using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace RavenCouriers.Items
{
    // Shared Arabella font, parchment paper sprite, and tintable wax seal sprite provider
    // used by LetterEditor, BookEditor, and WallParchment UI surfaces.
    internal static class ParchmentFontProvider
    {
        internal static readonly Color32 DefaultWaxColor = new Color32(146, 52, 42, 255);
        internal static readonly Color32 DefaultMarkColor = new Color32(232, 198, 150, 255);

        private static TMP_FontAsset _arabellaFont;
        private static TMP_FontAsset _letterFont;
        private static Sprite _paperSprite;
        private static Sprite _sealSprite;
        private static readonly Dictionary<string, Sprite> EmblemSprites = new Dictionary<string, Sprite>();

        internal static bool IsArabellaFont(TMP_FontAsset font) =>
            font != null && _arabellaFont != null && font == _arabellaFont;

        internal static TMP_FontAsset GetLetterFont()
        {
            if (_letterFont == null)
            {
                _arabellaFont = LoadArabella();
                if (_arabellaFont != null)
                {
                    _letterFont = _arabellaFont;
                }
                else if (GUIManager.Instance != null)
                {
                    _letterFont = GUIManager.Instance.TMP_AveriaSansLibre;
                    Plugin.Error("Arabella could not be loaded; using Valheim's text font for this session.");
                }
            }

            return _letterFont;
        }

        internal static Sprite GetPaperSprite()
        {
            if (_paperSprite == null) _paperSprite = CreatePaperSprite();
            return _paperSprite;
        }

        internal static Sprite GetSealSprite()
        {
            if (_sealSprite == null) _sealSprite = CreateNeutralSealSprite();
            return _sealSprite;
        }

        internal static GameObject CreateSealObject(Transform parent, Vector2 position,
            Color waxColor, string markText, Color markColor, float size = 54f)
        {
            var seal = new GameObject("LetterWaxSeal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            seal.transform.SetParent(parent, false);
            var rect = seal.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);

            Image image = seal.GetComponent<Image>();
            image.sprite = GetSealSprite();
            image.color = waxColor;
            image.raycastTarget = false;

            var markObject = new GameObject("SealMark", typeof(RectTransform), typeof(Text));
            markObject.transform.SetParent(seal.transform, false);
            var markRect = markObject.GetComponent<RectTransform>();
            markRect.anchorMin = new Vector2(0.5f, 0.5f);
            markRect.anchorMax = new Vector2(0.5f, 0.5f);
            markRect.pivot = new Vector2(0.5f, 0.5f);
            markRect.anchoredPosition = Vector2.zero;
            markRect.sizeDelta = new Vector2(size, size);

            Text mark = markObject.GetComponent<Text>();
            if (GUIManager.Instance != null) mark.font = GUIManager.Instance.NorseBold;
            mark.fontSize = Mathf.RoundToInt(size * 19f / 54f);
            mark.color = markColor;
            mark.alignment = TextAnchor.MiddleCenter;
            mark.text = string.IsNullOrEmpty(markText) ? "RC" : markText;
            mark.raycastTarget = false;

            var glyphObject = new GameObject("SealGlyph", typeof(RectTransform), typeof(Image));
            glyphObject.transform.SetParent(seal.transform, false);
            var glyphRect = glyphObject.GetComponent<RectTransform>();
            glyphRect.anchorMin = new Vector2(0.5f, 0.5f);
            glyphRect.anchorMax = new Vector2(0.5f, 0.5f);
            glyphRect.pivot = new Vector2(0.5f, 0.5f);
            glyphRect.anchoredPosition = Vector2.zero;
            glyphRect.sizeDelta = new Vector2(size * 0.56f, size * 0.56f);

            Image glyphImage = glyphObject.GetComponent<Image>();
            glyphImage.color = markColor;
            glyphImage.preserveAspect = true;
            glyphImage.raycastTarget = false;
            glyphObject.SetActive(false);

            return seal;
        }

        internal static void UpdateSealObject(GameObject seal, string colorId, string emblemId)
        {
            if (seal == null) return;

            WaxSealColor wax = WaxSealCatalog.GetColor(colorId);
            WaxSealEmblem emblem = WaxSealCatalog.GetEmblem(emblemId);

            var waxColor = new Color32(wax.R, wax.G, wax.B, 255);
            var markColor = new Color32(wax.MarkR, wax.MarkG, wax.MarkB, 255);

            Image disc = seal.GetComponent<Image>();
            if (disc != null) disc.color = waxColor;

            Transform markTransform = seal.transform.Find("SealMark");
            Transform glyphTransform = seal.transform.Find("SealGlyph");

            Sprite emblemSprite = GetEmblemSprite(emblem.Id);
            if (emblemSprite != null && glyphTransform != null)
            {
                if (markTransform != null) markTransform.gameObject.SetActive(false);
                glyphTransform.gameObject.SetActive(true);
                Image glyphImage = glyphTransform.GetComponent<Image>();
                if (glyphImage != null)
                {
                    glyphImage.sprite = emblemSprite;
                    glyphImage.color = markColor;
                }
            }
            else
            {
                if (glyphTransform != null) glyphTransform.gameObject.SetActive(false);
                if (markTransform != null)
                {
                    markTransform.gameObject.SetActive(true);
                    Text mark = markTransform.GetComponent<Text>();
                    if (mark != null)
                    {
                        mark.text = emblem.Monogram;
                        mark.color = markColor;
                    }
                }
            }
        }

        private static Sprite GetEmblemSprite(string emblemId)
        {
            string normalized = WaxSealCatalog.NormalizeEmblemId(emblemId);
            if (normalized == WaxSealCatalog.DefaultEmblemId) return null;
            if (EmblemSprites.TryGetValue(normalized, out Sprite cached) && cached != null) return cached;

            Sprite created = CreateEmblemSprite(normalized);
            if (created != null) EmblemSprites[normalized] = created;
            return created;
        }

        private static Sprite CreateEmblemSprite(string emblemId)
        {
            const int size = 32;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - 15.5f) / 14f;
                    float ny = (y - 15.5f) / 14f;
                    bool on = false;

                    if (emblemId == "shield")
                    {
                        float halfWidth = ny >= 0f ? 0.72f : Mathf.Max(0f, 0.72f * (1f + ny * 0.95f));
                        bool inside = Mathf.Abs(nx) <= halfWidth && ny <= 0.80f && ny >= -0.92f;
                        bool border = inside && (Mathf.Abs(nx) >= halfWidth - 0.16f || ny >= 0.64f || ny <= -0.76f);
                        bool cross = inside && (Mathf.Abs(nx) < 0.11f || Mathf.Abs(ny - 0.12f) < 0.11f);
                        on = border || cross;
                    }
                    else if (emblemId == "crown")
                    {
                        bool baseBand = ny >= -0.62f && ny <= -0.34f && Mathf.Abs(nx) <= 0.82f;
                        bool leftPeak = nx >= -0.82f && nx <= -0.35f && ny >= -0.34f && ny <= 0.45f - Mathf.Abs(nx + 0.58f) * 1.4f;
                        bool midPeak = Mathf.Abs(nx) <= 0.34f && ny >= -0.34f && ny <= 0.72f - Mathf.Abs(nx) * 1.9f;
                        bool rightPeak = nx >= 0.35f && nx <= 0.82f && ny >= -0.34f && ny <= 0.45f - Mathf.Abs(nx - 0.58f) * 1.4f;
                        on = baseBand || leftPeak || midPeak || rightPeak;
                    }
                    else if (emblemId == "rune")
                    {
                        // Othala / Ansuz-inspired Nordic rune silhouette.
                        bool stem = Mathf.Abs(nx + 0.18f) <= 0.11f && Mathf.Abs(ny) <= 0.85f;
                        bool upperBranch = nx >= -0.18f && nx <= 0.52f && Mathf.Abs(ny - (0.58f - (nx + 0.18f) * 0.65f)) <= 0.11f;
                        bool lowerBranch = nx >= -0.18f && nx <= 0.52f && Mathf.Abs(ny - (0.10f - (nx + 0.18f) * 0.65f)) <= 0.11f;
                        on = stem || upperBranch || lowerBranch;
                    }
                    else if (emblemId == "raven")
                    {
                        // Spread-wing raven silhouette.
                        bool body = Mathf.Abs(nx) <= 0.16f && ny >= -0.70f && ny <= 0.55f;
                        bool head = (nx - 0.08f) * (nx - 0.08f) + (ny - 0.56f) * (ny - 0.56f) <= 0.045f;
                        bool beak = nx >= 0.12f && nx <= 0.42f && ny >= 0.48f && ny <= 0.62f - (nx - 0.12f) * 0.4f;
                        float wingY = 0.25f - Mathf.Abs(nx) * 0.35f;
                        bool wings = Mathf.Abs(nx) >= 0.12f && Mathf.Abs(nx) <= 0.92f && ny >= wingY - 0.26f && ny <= wingY + 0.14f;
                        bool tail = Mathf.Abs(nx) <= 0.28f && ny <= -0.45f && ny >= -0.86f;
                        on = body || head || beak || wings || tail;
                    }

                    pixels[y * size + x] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }

            return SpriteFromPixels(pixels, size, "RavenCouriersEmblem_" + emblemId);
        }

        private static TMP_FontAsset LoadArabella()
        {
            const string resourceName = "RavenCouriers.Arabella.ttf";
            try
            {
                using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (resource == null)
                    {
                        Plugin.Error("Embedded Arabella font resource is missing.");
                        return null;
                    }

                    string directory = Path.Combine(Application.temporaryCachePath, "RavenCouriers");
                    Directory.CreateDirectory(directory);
                    string fontPath = Path.Combine(directory, "Arabella.ttf");
                    if (!File.Exists(fontPath) || new FileInfo(fontPath).Length != resource.Length)
                    {
                        using (FileStream output = File.Create(fontPath))
                        {
                            resource.CopyTo(output);
                        }
                    }

                    TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(
                        fontPath, 0, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024);
                    if (font == null)
                    {
                        Plugin.Error("TextMeshPro could not create an Arabella font asset.");
                        return null;
                    }

                    font.name = "Arabella Letter";
                    font.hideFlags = HideFlags.HideAndDontSave;
                    Plugin.Info("Arabella letter font loaded directly from the embedded TTF.");
                    return font;
                }
            }
            catch (Exception ex)
            {
                Plugin.Error("Arabella font load failed: " + ex);
                return null;
            }
        }

        private static Sprite CreatePaperSprite()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            var random = new System.Random(7319);
            var baseColor = new Color32(226, 207, 162, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float edgeDistance = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                    float edgeShade = edgeDistance < 8f ? (8f - edgeDistance) * 3.2f : 0f;
                    float fibre = ((x * 13 + y * 7) % 29 == 0) ? -5f : 0f;
                    int noise = random.Next(-5, 6);
                    int shade = Mathf.RoundToInt(edgeShade + fibre + noise);
                    pixels[y * size + x] = new Color32(
                        ClampByte(baseColor.r - shade),
                        ClampByte(baseColor.g - shade),
                        ClampByte(baseColor.b - shade),
                        255);
                }
            }

            return SpriteFromPixels(pixels, size, "RavenCouriersLetterPaper");
        }

        // Neutral grayscale sculpted wax seal (128x128) so Image.color tints it to any WaxSealCatalog color.
        private static Sprite CreateNeutralSealSprite()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            const float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = (y - center) / 56f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / 56f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);

                    // Organic 9-lobe molten wax edge matching ParchmentLetter.png.
                    float edgeRadius = 0.90f + 0.065f * Mathf.Sin(angle * 9f + 0.4f) + 0.025f * Mathf.Cos(angle * 5f - 1.1f);
                    if (dist > edgeRadius)
                    {
                        // Soft subtle contact shadow outside the wax rim.
                        float shadowDist = dist - edgeRadius;
                        if (shadowDist < 0.08f && dx - dy > -0.4f)
                        {
                            byte a = (byte)Mathf.RoundToInt((1f - shadowDist / 0.08f) * 95f);
                            pixels[y * size + x] = new Color32(18, 12, 8, a);
                        }
                        else
                        {
                            pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    // Directional light from top-left (-dx, +dy in texture space).
                    float light = Mathf.Clamp((-dx * 0.65f + dy * 0.75f), -1f, 1f);
                    float v = 198f;

                    if (dist > edgeRadius - 0.11f)
                    {
                        // Dark outer wax bevel rim.
                        float t = (edgeRadius - dist) / 0.11f;
                        v = Mathf.Lerp(112f, 198f, t);
                    }
                    else if (dist > 0.62f)
                    {
                        // Raised outer wax collar with top-left specular highlight.
                        v = 210f + light * 34f;
                    }
                    else if (dist > 0.54f)
                    {
                        // Recessed ring groove around the stamped basin.
                        v = 148f + light * 18f;
                    }
                    else
                    {
                        // Inner stamped wax basin.
                        v = 186f + light * 14f;
                    }

                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
                    pixels[y * size + x] = new Color32(b, b, b, 255);
                }
            }

            return SpriteFromPixels(pixels, size, "RavenCouriersWaxSeal");
        }

        internal static Sprite SpriteFromPixels(Color32[] pixels, int size, string name)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static byte ClampByte(int value)
        {
            return (byte)Mathf.Clamp(value, 0, 255);
        }
    }
}
