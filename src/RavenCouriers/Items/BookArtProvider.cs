using System;
using UnityEngine;

namespace RavenCouriers.Items
{
    // Procedural medieval tome sprites for BookEditor: mahogany leather cover, burnished
    // brass corners & clasp, two-page vellum spread with curved spine gutter, silk ribbon,
    // colophon medallion, and bottom leather control tray. Cached once per session.
    internal static class BookArtProvider
    {
        private static Sprite _coverSprite;
        private static Sprite _spreadSprite;
        private static Sprite _cornerBracketSprite;
        private static Sprite _claspSprite;
        private static Sprite _ribbonSprite;
        private static Sprite _colophonSprite;
        private static Sprite _traySprite;

        internal static Sprite GetCoverSprite()
        {
            if (_coverSprite == null) _coverSprite = CreateCoverSprite();
            return _coverSprite;
        }

        internal static Sprite GetSpreadSprite()
        {
            if (_spreadSprite == null) _spreadSprite = CreateSpreadSprite();
            return _spreadSprite;
        }

        internal static Sprite GetCornerBracketSprite()
        {
            if (_cornerBracketSprite == null) _cornerBracketSprite = CreateCornerBracketSprite();
            return _cornerBracketSprite;
        }

        internal static Sprite GetClaspSprite()
        {
            if (_claspSprite == null) _claspSprite = CreateClaspSprite();
            return _claspSprite;
        }

        internal static Sprite GetRibbonSprite()
        {
            if (_ribbonSprite == null) _ribbonSprite = CreateRibbonSprite();
            return _ribbonSprite;
        }

        internal static Sprite GetColophonSprite()
        {
            if (_colophonSprite == null) _colophonSprite = CreateColophonSprite();
            return _colophonSprite;
        }

        internal static Sprite GetTraySprite()
        {
            if (_traySprite == null) _traySprite = CreateTraySprite();
            return _traySprite;
        }

        private static Sprite CreateCoverSprite()
        {
            const int w = 540;
            const int h = 350;
            var pixels = new Color32[w * h];
            var random = new System.Random(2041);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    int edge = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));

                    if (edge < 4)
                    {
                        pixels[y * w + x] = new Color32(26, 12, 7, 255);
                        continue;
                    }

                    // Base mahogany leather with subtle warm pebble grain.
                    float r = 78f;
                    float g = 40f;
                    float b = 25f;

                    float centerDist = Mathf.Sqrt((nx - 0.5f) * (nx - 0.5f) + (ny - 0.5f) * (ny - 0.5f));
                    float sheen = Mathf.Max(0f, 1f - centerDist * 1.45f) * 16f;
                    r += sheen;
                    g += sheen * 0.62f;
                    b += sheen * 0.42f;

                    // Outer dark leather bevel.
                    if (edge < 12)
                    {
                        float t = (edge - 4) / 8f;
                        float factor = 0.55f + 0.45f * t;
                        r *= factor;
                        g *= factor;
                        b *= factor;
                    }

                    // Recessed spine channel down the center.
                    float spineDx = Mathf.Abs(nx - 0.5f);
                    if (spineDx < 0.045f)
                    {
                        float groove = Mathf.Cos((spineDx / 0.045f) * (Mathf.PI * 0.5f));
                        float shade = 1f - groove * 0.46f;
                        r *= shade;
                        g *= shade;
                        b *= shade;
                    }

                    // Woven crimson-and-gold spine headbands at top and bottom.
                    if (spineDx < 0.048f && (y < 18 || y >= h - 18))
                    {
                        bool goldThread = ((x / 3) + (y / 3)) % 2 == 0;
                        if (goldThread)
                        {
                            r = 216f; g = 180f; b = 88f;
                        }
                        else
                        {
                            r = 140f; g = 36f; b = 32f;
                        }
                    }

                    // Double blind-tooled antique gold border.
                    bool outerTool = edge == 13 || edge == 14;
                    bool innerTool = edge == 19;
                    if (outerTool || innerTool)
                    {
                        float mult = outerTool ? 1f : 0.72f;
                        r = Mathf.Lerp(r, 166f * mult, 0.78f);
                        g = Mathf.Lerp(g, 132f * mult, 0.78f);
                        b = Mathf.Lerp(b, 58f * mult, 0.78f);
                    }

                    int grain = random.Next(-5, 6);
                    pixels[y * w + x] = new Color32(
                        ClampByte(r + grain),
                        ClampByte(g + grain * 0.7f),
                        ClampByte(b + grain * 0.5f),
                        255);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersBookCover");
        }

        private static Sprite CreateSpreadSprite()
        {
            const int w = 768;
            const int h = 480;
            var pixels = new Color32[w * h];
            var random = new System.Random(8419);

            const int sideStack = 18;
            const int bottomStack = 14;

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);

                    // Left, right, and bottom stacked page-block edges.
                    bool inLeftStack = x < sideStack;
                    bool inRightStack = x >= w - sideStack;
                    bool inBottomStack = y < bottomStack;

                    if (inLeftStack || inRightStack || inBottomStack)
                    {
                        int distFromOuter = inLeftStack
                            ? x
                            : inRightStack
                                ? (w - 1 - x)
                                : y;
                        int step = distFromOuter / 2;
                        float sheetShade = (step % 2 == 0) ? 0.94f : 0.78f;
                        float edgeDark = 0.72f + 0.28f * Mathf.Clamp01(distFromOuter / 14f);
                        int noise = random.Next(-3, 4);
                        pixels[y * w + x] = new Color32(
                            ClampByte(226f * sheetShade * edgeDark + noise),
                            ClampByte(206f * sheetShade * edgeDark + noise),
                            ClampByte(162f * sheetShade * edgeDark + noise),
                            255);
                        continue;
                    }

                    // Main vellum page body.
                    float r = 232f;
                    float g = 215f;
                    float b = 176f;

                    // Top edge soft shadow.
                    int topDist = h - 1 - y;
                    if (topDist < 10)
                    {
                        float t = topDist / 10f;
                        float factor = 0.78f + 0.22f * t;
                        r *= factor; g *= factor; b *= factor;
                    }

                    // 3D curved spine gutter shading toward x = 0.5.
                    float spineDist = Mathf.Abs(nx - 0.5f);
                    if (spineDist < 0.085f)
                    {
                        float t = spineDist / 0.085f;
                        float gutter = Mathf.Cos(t * (Mathf.PI * 0.5f));
                        float shade = 1f - gutter * 0.44f;
                        r *= shade;
                        g *= shade * 0.98f;
                        b *= shade * 0.94f;
                    }
                    else if (spineDist < 0.26f)
                    {
                        // Gentle sunlit page crown beside the gutter.
                        float crown = Mathf.Sin(((spineDist - 0.085f) / 0.175f) * Mathf.PI) * 9f;
                        r += crown;
                        g += crown * 0.9f;
                        b += crown * 0.75f;
                    }

                    // Crisp stitched center crease line.
                    if (Math.Abs(x - w / 2) <= 1)
                    {
                        bool stitch = (y % 24) < 6;
                        r *= stitch ? 0.45f : 0.62f;
                        g *= stitch ? 0.40f : 0.58f;
                        b *= stitch ? 0.35f : 0.52f;
                    }

                    // Illuminated inner manuscript frames on left and right pages.
                    int halfW = w / 2;
                    bool onLeftPage = x < halfW;
                    int px = onLeftPage ? (x - sideStack) : (x - halfW - 14);
                    int pw = onLeftPage ? (halfW - sideStack - 14) : (w - sideStack - halfW - 14);
                    int py = y - bottomStack;
                    int ph = h - bottomStack - 12;

                    if (px >= 0 && px < pw && py >= 0 && py < ph)
                    {
                        int frameDist = Math.Min(Math.Min(px, pw - 1 - px), Math.Min(py, ph - 1 - py));
                        if (frameDist == 10)
                        {
                            // Outer antique gold hairline.
                            r = Mathf.Lerp(r, 174f, 0.55f);
                            g = Mathf.Lerp(g, 136f, 0.55f);
                            b = Mathf.Lerp(b, 58f, 0.55f);
                        }
                        else if (frameDist == 14)
                        {
                            // Inner warm sepia hairline.
                            r = Mathf.Lerp(r, 118f, 0.42f);
                            g = Mathf.Lerp(g, 86f, 0.42f);
                            b = Mathf.Lerp(b, 52f, 0.42f);
                        }

                        // Corner diamond florets.
                        bool nearCornerX = px >= 8 && px <= 20 || px >= pw - 21 && px <= pw - 9;
                        bool nearCornerY = py >= 8 && py <= 20 || py >= ph - 21 && py <= ph - 9;
                        if (nearCornerX && nearCornerY && frameDist >= 8 && frameDist <= 16)
                        {
                            r = Mathf.Lerp(r, 166f, 0.5f);
                            g = Mathf.Lerp(g, 126f, 0.5f);
                            b = Mathf.Lerp(b, 48f, 0.5f);
                        }

                        // Header divider rule (top ~13% of page).
                        int headerRuleY = ph - 62;
                        if (py == headerRuleY && px >= 26 && px <= pw - 26)
                        {
                            r = Mathf.Lerp(r, 128f, 0.55f);
                            g = Mathf.Lerp(g, 92f, 0.55f);
                            b = Mathf.Lerp(b, 52f, 0.55f);
                        }

                        // Subtle manuscript ruling lines across the writing zone.
                        if (py >= 42 && py < headerRuleY - 14 && px >= 28 && px <= pw - 28 && (py % 26) == 0)
                        {
                            r = Mathf.Lerp(r, 146f, 0.14f);
                            g = Mathf.Lerp(g, 118f, 0.14f);
                            b = Mathf.Lerp(b, 82f, 0.14f);
                        }
                    }

                    float fibre = ((x * 11 + y * 5) % 31 == 0) ? -4f : 0f;
                    int grain = random.Next(-4, 5);
                    pixels[y * w + x] = new Color32(
                        ClampByte(r + fibre + grain),
                        ClampByte(g + fibre + grain),
                        ClampByte(b + fibre + grain),
                        255);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersBookSpread");
        }

        // Top-left L-bracket plate (96x96); rotated/flipped via localScale for the other 3 corners.
        // In Unity texture space y=0 is bottom, so top-left of the sprite corresponds to high y, low x.
        private static Sprite CreateCornerBracketSprite()
        {
            const int size = 96;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                int fromTop = size - 1 - y;
                for (int x = 0; x < size; x++)
                {
                    // L-shape arms: 24px thick, 88px long, with a chamfered outer tip.
                    bool inHorizontalArm = fromTop < 24 && x < 88 - fromTop * 0.45f;
                    bool inVerticalArm = x < 24 && fromTop < 88 - x * 0.45f;
                    bool inInnerCorner = x < 34 && fromTop < 34 && (x + fromTop) < 48;

                    if (!inHorizontalArm && !inVerticalArm && !inInnerCorner)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Edge bevel calculation.
                    int edgeDist = Math.Min(x, fromTop);
                    bool outerRim = edgeDist < 3 || (fromTop >= 21 && x >= 21 && (x + fromTop) >= 45);

                    float r = 201f, g = 164f, b = 75f; // Burnished brass base
                    if (outerRim)
                    {
                        r = 92f; g = 68f; b = 22f;
                    }
                    else if (edgeDist < 7)
                    {
                        // Top-left bevel highlight.
                        r = 237f; g = 211f; b = 130f;
                    }

                    // Three raised brass rivets.
                    if (IsRivet(x, fromTop, 13, 13) || IsRivet(x, fromTop, 56, 12) || IsRivet(x, fromTop, 12, 56))
                    {
                        r = 246f; g = 224f; b = 152f;
                    }

                    pixels[y * size + x] = new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
                }
            }

            return SpriteFromPixels(pixels, size, size, "RavenCouriersBrassCorner");
        }

        private static bool IsRivet(int x, int y, int cx, int cy)
        {
            int dx = x - cx;
            int dy = y - cy;
            return dx * dx + dy * dy <= 16;
        }

        private static Sprite CreateClaspSprite()
        {
            const int w = 52;
            const int h = 116;
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = Math.Abs((y / (float)(h - 1)) - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float maxH = 1f - Mathf.Max(0f, nx - 0.55f) * 0.85f;
                    if (ny > maxH)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool border = x < 3 || x >= w - 3 || ny > maxH - 0.08f;
                    float r = 204f, g = 166f, b = 74f;
                    if (border)
                    {
                        r = 84f; g = 60f; b = 20f;
                    }
                    else
                    {
                        // Raised center diamond boss matching book1.png.
                        float boss = Mathf.Abs(nx - 0.48f) * 1.4f + ny * 0.9f;
                        if (boss < 0.42f)
                        {
                            r = 238f; g = 212f; b = 128f;
                        }
                        else if (boss < 0.52f)
                        {
                            r = 128f; g = 96f; b = 34f;
                        }
                    }

                    pixels[y * w + x] = new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersBrassClasp");
        }

        private static Sprite CreateRibbonSprite()
        {
            const int w = 44;
            const int h = 240;
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x / (float)(w - 1)) - 0.5f) * 2f; // 0 center, 1 edge
                    int notchCutoff = Mathf.RoundToInt((1f - nx) * 24f);
                    if (y < notchCutoff)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float r = 136f, g = 28f, b = 28f;
                    float sheen = (1f - nx) * 28f;
                    r += sheen;
                    g += sheen * 0.35f;
                    b += sheen * 0.30f;

                    // Gold woven edge trim.
                    if (nx > 0.78f && nx < 0.90f)
                    {
                        r = 210f; g = 175f; b = 88f;
                    }
                    else if (nx >= 0.90f)
                    {
                        r = 78f; g = 16f; b = 16f;
                    }

                    pixels[y * w + x] = new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersSilkRibbon");
        }

        private static Sprite CreateColophonSprite()
        {
            const int size = 160;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - (size - 1) * 0.5f) / (size * 0.45f);
                    float ny = (y - (size - 1) * 0.5f) / (size * 0.45f);
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    bool outerRing = Mathf.Abs(dist - 0.88f) < 0.032f;
                    bool innerRing = Mathf.Abs(dist - 0.62f) < 0.025f;
                    float star = Mathf.Abs(Mathf.Cos(angle * 4f));
                    bool points = dist <= 0.84f && dist >= 0.16f && star > 0.88f && dist < 0.72f + star * 0.14f;
                    bool centerGem = dist < 0.14f;

                    if (outerRing || innerRing || points || centerGem)
                    {
                        bool goldAccent = outerRing || centerGem;
                        pixels[y * size + x] = goldAccent
                            ? new Color32(166, 124, 48, 220)
                            : new Color32(108, 76, 42, 190);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            return SpriteFromPixels(pixels, size, size, "RavenCouriersColophon");
        }

        private static Sprite CreateTraySprite()
        {
            const int w = 540;
            const int h = 36;
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int edge = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                    if (edge < 2)
                    {
                        pixels[y * w + x] = new Color32(24, 12, 7, 245);
                        continue;
                    }
                    if (edge == 3)
                    {
                        pixels[y * w + x] = new Color32(168, 134, 62, 235);
                        continue;
                    }

                    float shade = 0.85f + 0.15f * Mathf.Sin((y / (float)(h - 1)) * Mathf.PI);
                    pixels[y * w + x] = new Color32(
                        ClampByte(64f * shade),
                        ClampByte(34f * shade),
                        ClampByte(22f * shade),
                        245);
                }
            }

            return SpriteFromPixels(pixels, w, h, "RavenCouriersBookTray");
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
