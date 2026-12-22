using System;
using UnityEngine;

namespace RavenCouriers.Items
{
    // Procedural medieval courier scroll sprites for LetterEditor: deckled parchment sheet,
    // top & bottom curled scroll rolls with spiral end-caps, sepia raven stationery crest,
    // and twin notched ribbon tails behind the wax seal. Cached once per session.
    internal static class LetterArtProvider
    {
        private static Sprite _scrollSheetSprite;
        private static Sprite _scrollRollSprite;
        private static Sprite _ravenCrestSprite;
        private static Sprite _ribbonTailsSprite;

        internal static Sprite GetScrollSheetSprite()
        {
            if (_scrollSheetSprite == null) _scrollSheetSprite = CreateScrollSheetSprite();
            return _scrollSheetSprite;
        }

        internal static Sprite GetScrollRollSprite()
        {
            if (_scrollRollSprite == null) _scrollRollSprite = CreateScrollRollSprite();
            return _scrollRollSprite;
        }

        internal static Sprite GetRavenCrestSprite()
        {
            if (_ravenCrestSprite == null) _ravenCrestSprite = CreateRavenCrestSprite();
            return _ravenCrestSprite;
        }

        internal static Sprite GetRibbonTailsSprite()
        {
            if (_ribbonTailsSprite == null) _ribbonTailsSprite = CreateRibbonTailsSprite();
            return _ribbonTailsSprite;
        }

        private static Sprite CreateScrollSheetSprite()
        {
            const int w = 512;
            const int h = 420;
            var pixels = new Color32[w * h];
            var random = new System.Random(5109);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);

                // Subtle organic deckle + two small parchment notches matching ParchmentLetter.png.
                float leftEdge = 10f + Mathf.Sin(ny * 23f) * 2.2f + Mathf.Cos(ny * 53f) * 1.1f;
                float rightEdge = w - 11f + Mathf.Cos(ny * 19f) * 2.2f + Mathf.Sin(ny * 47f) * 1.1f;

                float leftNotch = Mathf.Max(0f, 1f - Mathf.Abs(ny - 0.64f) * 48f) * 12f;
                float rightNotch = Mathf.Max(0f, 1f - Mathf.Abs(ny - 0.44f) * 48f) * 12f;
                leftEdge += leftNotch;
                rightEdge -= rightNotch;

                for (int x = 0; x < w; x++)
                {
                    if (x < leftEdge || x > rightEdge)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float nx = x / (float)(w - 1);
                    float distLeft = x - leftEdge;
                    float distRight = rightEdge - x;
                    float edgeDist = Mathf.Min(distLeft, distRight);

                    // Warm antique vellum gradient: bright center, softly aged edges.
                    float radial = Mathf.Sqrt((nx - 0.5f) * (nx - 0.5f) + (ny - 0.5f) * (ny - 0.5f));
                    float r = 235f - radial * 24f;
                    float g = 218f - radial * 28f;
                    float b = 178f - radial * 34f;

                    // Darkened deckle border.
                    if (edgeDist < 2.2f)
                    {
                        r *= 0.48f; g *= 0.44f; b *= 0.38f;
                    }
                    else if (edgeDist < 10f)
                    {
                        float t = (edgeDist - 2.2f) / 7.8f;
                        float factor = 0.72f + 0.28f * t;
                        r *= factor; g *= factor; b *= factor;
                    }

                    // Cast shadows from the top and bottom curled scroll cylinders.
                    int topDist = h - 1 - y;
                    if (topDist < 34)
                    {
                        float t = topDist / 34f;
                        float shadow = 0.60f + 0.40f * Mathf.SmoothStep(0f, 1f, t);
                        r *= shadow; g *= shadow * 0.97f; b *= shadow * 0.94f;
                    }
                    if (y < 34)
                    {
                        float t = y / 34f;
                        float shadow = 0.64f + 0.36f * Mathf.SmoothStep(0f, 1f, t);
                        r *= shadow; g *= shadow * 0.97f; b *= shadow * 0.94f;
                    }

                    // Delicate sepia side rules.
                    bool innerLine = (Mathf.Abs(distLeft - 22f) < 0.7f || Mathf.Abs(distRight - 22f) < 0.7f)
                        && y > 38 && y < h - 38;
                    if (innerLine)
                    {
                        r = Mathf.Lerp(r, 118f, 0.42f);
                        g = Mathf.Lerp(g, 86f, 0.42f);
                        b = Mathf.Lerp(b, 50f, 0.42f);
                    }

                    // Tapered ornamental header divider rule.
                    int headerRuleY = h - 94;
                    if (Math.Abs(y - headerRuleY) <= 0 && nx >= 0.08f && nx <= 0.92f)
                    {
                        r = Mathf.Lerp(r, 120f, 0.58f);
                        g = Mathf.Lerp(g, 84f, 0.58f);
                        b = Mathf.Lerp(b, 48f, 0.58f);
                    }

                    // Faint writing lines across the body area.
                    if (y >= 96 && y <= headerRuleY - 16 && nx >= 0.08f && nx <= 0.92f && (y % 26) == 0)
                    {
                        r = Mathf.Lerp(r, 146f, 0.14f);
                        g = Mathf.Lerp(g, 118f, 0.14f);
                        b = Mathf.Lerp(b, 82f, 0.14f);
                    }

                    // Subtle signature baseline at bottom right.
                    if (y == 62 && nx >= 0.52f && nx <= 0.82f)
                    {
                        r = Mathf.Lerp(r, 126f, 0.32f);
                        g = Mathf.Lerp(g, 96f, 0.32f);
                        b = Mathf.Lerp(b, 62f, 0.32f);
                    }

                    float fibre = ((x * 13 + y * 7) % 29 == 0) ? -4f : 0f;
                    int noise = random.Next(-4, 5);
                    pixels[y * w + x] = new Color32(
                        ClampByte(r + fibre + noise),
                        ClampByte(g + fibre + noise),
                        ClampByte(b + fibre + noise),
                        255);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersScrollSheet");
        }

        private static Sprite CreateScrollRollSprite()
        {
            const int w = 560;
            const int h = 56;
            var pixels = new Color32[w * h];
            var random = new System.Random(6203);

            const float capWidth = 34f;
            const float centerY = (h - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                float ny = (y - centerY) / (h * 0.48f); // -1 bottom, +1 top
                for (int x = 0; x < w; x++)
                {
                    // Taper ends slightly into spiral caps.
                    float inLeftCap = x < capWidth ? 1f - x / capWidth : 0f;
                    float inRightCap = x > w - 1 - capWidth ? 1f - (w - 1 - x) / capWidth : 0f;
                    float capDepth = Mathf.Max(inLeftCap, inRightCap);

                    if (capDepth > 0f)
                    {
                        // Spiral curled parchment end-cap ellipse.
                        float capCx = x < w * 0.5f ? capWidth * 0.52f : w - 1 - capWidth * 0.52f;
                        float dx = (x - capCx) / (capWidth * 0.52f);
                        float dy = ny;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        if (dist > 1.0f)
                        {
                            pixels[y * w + x] = new Color32(0, 0, 0, 0);
                            continue;
                        }

                        // Concentric spiral rings + dark hollow center.
                        float ring = Mathf.Sin(dist * 17f);
                        float shade = dist < 0.28f
                            ? 0.28f
                            : 0.52f + 0.24f * ring + dy * 0.16f;
                        int noise = random.Next(-3, 4);
                        pixels[y * w + x] = new Color32(
                            ClampByte(218f * shade + noise),
                            ClampByte(192f * shade + noise),
                            ClampByte(144f * shade + noise),
                            255);
                        continue;
                    }

                    if (Mathf.Abs(ny) > 0.92f)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // 3D cylindrical vertical lighting: bright top-front highlight, deep underside shadow.
                    float curve = Mathf.Clamp(ny * 0.72f + 0.30f, -1f, 1f);
                    float light = 0.68f + 0.38f * curve;
                    float edgeFade = Mathf.Abs(ny) > 0.82f ? 0.62f : 1f;

                    float r = 236f * light * edgeFade;
                    float g = 214f * light * edgeFade;
                    float b = 168f * light * edgeFade;

                    // Subtle lengthwise shading variation for hand-rolled paper feel.
                    float wave = Mathf.Sin(x * 0.032f) * 4f;
                    int grain = random.Next(-3, 4);
                    pixels[y * w + x] = new Color32(
                        ClampByte(r + wave + grain),
                        ClampByte(g + wave + grain),
                        ClampByte(b + wave + grain),
                        255);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersScrollRoll");
        }

        private static Sprite CreateRavenCrestSprite()
        {
            const int size = 64;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y - 31.5f) / 28f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - 31.5f) / 28f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    bool ring = Mathf.Abs(dist - 0.88f) < 0.045f;
                    bool body = Mathf.Abs(nx) <= 0.14f && ny >= -0.62f && ny <= 0.45f;
                    bool head = (nx - 0.08f) * (nx - 0.08f) + (ny - 0.48f) * (ny - 0.48f) <= 0.036f;
                    bool beak = nx >= 0.12f && nx <= 0.36f && ny >= 0.40f && ny <= 0.54f - (nx - 0.12f) * 0.42f;
                    float wingY = 0.22f - Mathf.Abs(nx) * 0.32f;
                    bool wings = Mathf.Abs(nx) >= 0.10f && Mathf.Abs(nx) <= 0.76f && ny >= wingY - 0.22f && ny <= wingY + 0.12f;
                    bool tail = Mathf.Abs(nx) <= 0.22f && ny <= -0.40f && ny >= -0.74f;

                    if (ring || body || head || beak || wings || tail)
                    {
                        pixels[y * size + x] = new Color32(102, 74, 46, 175);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            return SpriteFromPixels(pixels, size, size, "RavenCouriersRavenCrest");
        }

        private static Sprite CreateRibbonTailsSprite()
        {
            const int w = 48;
            const int h = 72;
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1); // 0 bottom, 1 top
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    bool leftTail = nx >= 0.10f && nx <= 0.45f;
                    bool rightTail = nx >= 0.55f && nx <= 0.90f;
                    if (!leftTail && !rightTail)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float localX = leftTail ? (nx - 0.10f) / 0.35f : (nx - 0.55f) / 0.35f;
                    float notch = (1f - Mathf.Abs(localX - 0.5f) * 2f) * 0.20f;
                    if (ny < notch)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float edge = Mathf.Abs(localX - 0.5f) * 2f;
                    float r = 132f + (1f - edge) * 22f;
                    float g = 28f + (1f - edge) * 8f;
                    float b = 26f + (1f - edge) * 6f;

                    if (edge > 0.78f && edge < 0.90f)
                    {
                        r = 205f; g = 170f; b = 82f;
                    }
                    else if (edge >= 0.90f)
                    {
                        r = 74f; g = 16f; b = 16f;
                    }

                    pixels[y * w + x] = new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 235);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersSealTails");
        }

        private static Sprite SpriteFromPixels(Color32[] pixels, int w, int h, string name)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static byte ClampByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
        }
    }
}
