using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace RavenCouriers.Items
{
    // A Valheim-framed parchment editor. A letter is a physical item, so its text is saved
    // on that item and follows normal inventory, container, drop and world-save paths.
    internal static class LetterEditor
    {
        private const float FrameWidth = 820f;
        private const float FrameHeight = 680f;
        private const float PaperWidth = 760f;
        private const float PaperHeight = 612f;
        private const float BodyWidth = 668f;
        private const float BodyHeight = 350f;
        private const float BodyFontSize = 40f;
        private const float TitleFontSize = 56f;
        private const float SignatureFontSize = 34f;

        private static readonly Color InkColor = new Color32(48, 37, 26, 255);
        private static readonly Color MutedInkColor = new Color32(88, 67, 45, 255);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private static GameObject _root;
        private static GameObject _inputObject;
        private static TMP_InputField _input;
        private static ItemDrop.ItemData _item;
        private static Inventory _sourceInventory;
        private static bool _open;
        private static bool _readOnly;
        private static bool _restoreCursor;
        private static CursorLockMode _previousCursorLock;
        private static bool _previousCursorVisible;
        private static TMP_FontAsset _letterFont;
        private static Sprite _paperSprite;
        private static Sprite _sealSprite;
        private static GameObject _sealButton;
        private static GameObject _sealObject;
        private static Text _sealButtonLabel;
        private static Text _sealStatus;
        private static TextMeshProUGUI _signatureText;
        private static bool _sealConfirmPending;

        internal static bool IsOpen => _open;

        internal static bool IsLetterInput(TMP_InputField input) => _input == input;

        internal static void OnCustomGUIAvailable()
        {
            if (_open) Close();
            _root = null;
            _inputObject = null;
            _input = null;
            _item = null;
            _sourceInventory = null;
            _sealButton = null;
            _sealObject = null;
            _sealButtonLabel = null;
            _sealStatus = null;
            _signatureText = null;
            _sealConfirmPending = false;

            if (GUIManager.Instance == null || GUIManager.CustomGUIFront == null) return;
            EnsureAssets();
            Build();
        }

        internal static void Open(ItemDrop.ItemData item, Inventory sourceInventory)
        {
            if (_root == null)
            {
                Plugin.Error("The letter editor is not built yet.");
                return;
            }
            if (item == null || sourceInventory == null) return;

            _item = item;
            _sourceInventory = sourceInventory;
            _sealConfirmPending = false;
            Player player = Player.m_localPlayer;
            _readOnly = player == null || sourceInventory != player.GetInventory() || LetterItem.IsSealed(item);

            _input.text = LetterItem.GetText(item);
            _input.readOnly = _readOnly;

            if (!_open)
            {
                _previousCursorLock = Cursor.lockState;
                _previousCursorVisible = Cursor.visible;
                _restoreCursor = true;
                GUIManager.BlockInput(true);
            }

            _open = true;
            _root.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (!_readOnly)
            {
                _input.ActivateInputField();
                _input.MoveTextEnd(false);
            }

            RefreshSealState();
        }

        internal static void Close()
        {
            if (!_open) return;

            SaveCurrentText();
            _open = false;
            if (_input != null) _input.DeactivateInputField();
            if (_root != null) _root.SetActive(false);
            GUIManager.BlockInput(false);

            if (_restoreCursor)
            {
                Cursor.lockState = _previousCursorLock;
                Cursor.visible = _previousCursorVisible;
                _restoreCursor = false;
            }

            _item = null;
            _sourceInventory = null;
            _sealConfirmPending = false;
        }

        private static void SaveCurrentText()
        {
            if (_item == null || _readOnly || _input == null) return;
            LetterItem.SetText(_item, _input.text);
        }

        private static void EnsureAssets()
        {
            if (_letterFont == null)
            {
                _letterFont = LoadArabella();
                if (_letterFont == null)
                {
                    _letterFont = GUIManager.Instance.TMP_AveriaSansLibre;
                    Plugin.Error("Arabella could not be loaded; using Valheim's text font for this session.");
                }
            }

            if (_paperSprite == null) _paperSprite = CreatePaperSprite();
            if (_sealSprite == null) _sealSprite = CreateSealSprite();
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

        private static void Build()
        {
            GUIManager gui = GUIManager.Instance;

            _root = new GameObject("RavenCouriersLetterEditor", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rootRect = _root.GetComponent<RectTransform>();
            rootRect.SetParent(GUIManager.CustomGUIFront.transform, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image dim = _root.GetComponent<Image>();
            dim.color = new Color(0.025f, 0.018f, 0.012f, 0.76f);
            dim.raycastTarget = true;

            _root.AddComponent<LetterEditorRuntime>();

            GameObject frame = gui.CreateWoodpanel(
                _root.transform,
                Center,
                Center,
                Vector2.zero,
                FrameWidth,
                FrameHeight,
                false);
            frame.name = "RavenCouriersLetterFrame";

            GameObject shadow = Panel("LetterShadow", frame.transform, new Color(0.12f, 0.075f, 0.035f, 0.55f),
                new Vector2(PaperWidth + 16f, PaperHeight + 16f), new Vector2(5f, -7f));
            shadow.transform.SetAsFirstSibling();

            GameObject paper = Panel("LetterPaper", frame.transform, Color.white,
                new Vector2(PaperWidth, PaperHeight), Vector2.zero);
            paper.GetComponent<Image>().sprite = _paperSprite;

            CreateLabel(gui, "LetterKicker", "RAVEN COURIER", paper.transform,
                new Vector2(46f, -38f), 280f, 24f, gui.NorseBold, 16, MutedInkColor, TextAnchor.UpperLeft);
            CreateTMPLabel("LetterTitle", "A Letter", paper.transform,
                new Vector2(42f, -66f), new Vector2(380f, 58f), TitleFontSize, InkColor);
            CreateLabel(gui, "LetterHint", "By raven, across the lands", paper.transform,
                new Vector2(500f, -77f), 212f, 24f, gui.AveriaSerif, 14, MutedInkColor, TextAnchor.UpperRight);

            BuildInput(paper.transform);

            _signatureText = CreateTMPLabel("LetterSignature", "", paper.transform,
                new Vector2(46f, -506f), new Vector2(610f, 46f), SignatureFontSize, InkColor);
            _signatureText.alignment = TextAlignmentOptions.BottomRight;
            _signatureText.overflowMode = TextOverflowModes.Ellipsis;

            _sealObject = CreateSeal(paper.transform, new Vector2(674f, -506f));

            _sealButton = gui.CreateButton("Seal letter", paper.transform, TopLeft, TopLeft,
                new Vector2(442f, -566f), 160f, 36f);
            _sealButton.name = "RavenCouriersSealLetter";
            _sealButton.transform.SetParent(paper.transform, false);
            SetRect(_sealButton.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft,
                new Vector2(442f, -566f), new Vector2(160f, 36f));
            Button sealButton = _sealButton.GetComponent<Button>();
            if (sealButton != null)
            {
                gui.ApplyButtonStyle(sealButton, 15);
                sealButton.onClick.AddListener(SealCurrentLetter);
            }
            _sealButtonLabel = _sealButton.GetComponentInChildren<Text>();

            _sealStatus = CreateLabel(gui, "LetterSealStatus", "", paper.transform,
                new Vector2(46f, -568f), 380f, 32f, gui.AveriaSerif, 14, MutedInkColor, TextAnchor.UpperLeft);

            GameObject done = gui.CreateButton("Done", paper.transform, TopLeft, TopLeft,
                new Vector2(618f, -566f), 100f, 36f);
            done.name = "RavenCouriersLetterDone";
            done.transform.SetParent(paper.transform, false);
            SetRect(done.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft,
                new Vector2(618f, -566f), new Vector2(100f, 36f));
            Button doneButton = done.GetComponent<Button>();
            if (doneButton != null)
            {
                gui.ApplyButtonStyle(doneButton, 15);
                doneButton.onClick.AddListener(Close);
            }

            _root.SetActive(false);
        }

        private static void BuildInput(Transform paper)
        {
            _inputObject = new GameObject("RavenCouriersLetterInput", typeof(RectTransform), typeof(Image));
            _inputObject.transform.SetParent(paper, false);
            SetRect(_inputObject.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft,
                new Vector2(46f, -142f), new Vector2(BodyWidth, BodyHeight));

            Image hitArea = _inputObject.GetComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;

            GameObject textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(_inputObject.transform, false);
            RectTransform viewport = textArea.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(4f, 10f);
            viewport.offsetMax = new Vector2(-8f, -4f);

            TextMeshProUGUI placeholder = CreateTMPText("Placeholder", textArea.transform,
                "Write your letter here...", new Color(MutedInkColor.r, MutedInkColor.g, MutedInkColor.b, 0.72f));
            TextMeshProUGUI text = CreateTMPText("Text", textArea.transform, "", InkColor);

            _input = _inputObject.AddComponent<TMP_InputField>();
            _input.textViewport = viewport;
            _input.textComponent = text;
            _input.placeholder = placeholder;
            _input.fontAsset = _letterFont;
            _input.pointSize = BodyFontSize;
            _input.lineType = TMP_InputField.LineType.MultiLineNewline;
            _input.characterLimit = LetterItem.MaxCharacters;
            _input.customCaretColor = true;
            _input.caretColor = InkColor;
            _input.caretWidth = 3;
            _input.selectionColor = new Color(0.48f, 0.34f, 0.18f, 0.32f);
            _input.onValueChanged.AddListener(OnTextChanged);
        }

        private static TextMeshProUGUI CreateTMPText(string name, Transform parent, string value, Color color)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = _letterFont;
            text.fontSize = BodyFontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.richText = false;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static TextMeshProUGUI CreateTMPLabel(string name, string value, Transform parent,
            Vector2 position, Vector2 size, float fontSize, Color color)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            SetRect(textObject.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, position, size);

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = _letterFont;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = false;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static void SealCurrentLetter()
        {
            if (_item == null || _readOnly || LetterItem.IsSealed(_item)) return;

            string body = _input != null ? _input.text : LetterItem.GetText(_item);
            if (string.IsNullOrWhiteSpace(body))
            {
                _sealConfirmPending = false;
                SetText(_sealStatus, "Write something before sealing.");
                return;
            }

            if (!_sealConfirmPending)
            {
                _sealConfirmPending = true;
                RefreshSealState();
                return;
            }

            Player player = Player.m_localPlayer;
            string signer = player != null ? player.GetPlayerName() : "";
            if (string.IsNullOrWhiteSpace(signer))
            {
                _sealConfirmPending = false;
                SetText(_sealStatus, "Your character name is not available yet.");
                return;
            }

            SaveCurrentText();
            if (!LetterItem.Seal(_item, signer))
            {
                _sealConfirmPending = false;
                SetText(_sealStatus, "The letter could not be sealed.");
                return;
            }

            _readOnly = true;
            _sealConfirmPending = false;
            if (_input != null)
            {
                _input.readOnly = true;
                _input.DeactivateInputField();
            }
            RefreshSealState();
        }

        private static void RefreshSealState()
        {
            bool sealedLetter = _item != null && LetterItem.IsSealed(_item);
            bool canSeal = _item != null && !_readOnly && !sealedLetter;

            if (_sealButton != null) _sealButton.SetActive(canSeal);
            if (_sealButtonLabel != null)
            {
                _sealButtonLabel.text = _sealConfirmPending ? "Confirm seal" : "Seal letter";
            }
            if (_sealObject != null) _sealObject.SetActive(sealedLetter);
            if (_signatureText != null)
            {
                _signatureText.text = sealedLetter ? LetterItem.SignatureLine(_item) : "";
            }

            if (sealedLetter) SetText(_sealStatus, "");
            else if (_sealConfirmPending) SetText(_sealStatus, "Sealing signs your name and cannot be undone.");
            else if (_readOnly) SetText(_sealStatus, "");
            else SetText(_sealStatus, "Draft. Seal before sending.");
        }

        private static void SetText(Text target, string value)
        {
            if (target != null) target.text = value;
        }

        private static void OnTextChanged(string value)
        {
            if (_item == null || _readOnly) return;
            LetterItem.SetText(_item, value);
        }

        private static GameObject Panel(string name, Transform parent, Color color, Vector2 size, Vector2 position)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(parent, false);
            SetRect(panel.GetComponent<RectTransform>(), Center, Center, Center, position, size);
            Image image = panel.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return panel;
        }

        private static Text CreateLabel(GUIManager gui, string name, string value, Transform parent,
            Vector2 position, float width, float height, Font font, int fontSize, Color color, TextAnchor alignment)
        {
            GameObject textObject = gui.CreateText(value, parent, TopLeft, TopLeft, position,
                font, fontSize, color, false, Color.clear, width, height, false);
            textObject.name = name;
            textObject.transform.SetParent(parent, false);
            SetRect(textObject.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, position, new Vector2(width, height));

            Text text = textObject.GetComponent<Text>();
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static GameObject CreateSeal(Transform parent, Vector2 position)
        {
            var seal = new GameObject("LetterWaxSeal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            seal.transform.SetParent(parent, false);
            SetRect(seal.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, position, new Vector2(54f, 54f));
            Image image = seal.GetComponent<Image>();
            image.sprite = _sealSprite;
            image.color = Color.white;
            image.raycastTarget = false;

            GameObject markObject = new GameObject("SealMark", typeof(RectTransform), typeof(Text));
            markObject.transform.SetParent(seal.transform, false);
            SetRect(markObject.GetComponent<RectTransform>(), Center, Center, Center, Vector2.zero, new Vector2(54f, 54f));
            Text mark = markObject.GetComponent<Text>();
            mark.font = GUIManager.Instance.NorseBold;
            mark.fontSize = 19;
            mark.color = new Color32(232, 198, 150, 255);
            mark.alignment = TextAnchor.MiddleCenter;
            mark.text = "RC";
            mark.raycastTarget = false;
            return seal;
        }

        private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 positionAnchor,
            Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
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

        private static Sprite CreateSealSprite()
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            var random = new System.Random(931);
            var wax = new Color32(126, 45, 36, 255);
            var dark = new Color32(78, 27, 23, 255);
            var highlight = new Color32(156, 65, 48, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - 31.5f;
                    float dy = y - 31.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float ragged = 27f + random.Next(-2, 3);
                    if (distance > ragged)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (distance > 23f) pixels[y * size + x] = dark;
                    else if (dx + dy < -14f) pixels[y * size + x] = highlight;
                    else pixels[y * size + x] = wax;
                }
            }

            return SpriteFromPixels(pixels, size, "RavenCouriersWaxSeal");
        }

        private static Sprite SpriteFromPixels(Color32[] pixels, int size, string name)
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

    internal sealed class LetterEditorRuntime : MonoBehaviour
    {
        private void Update()
        {
            if (!LetterEditor.IsOpen) return;

            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead())
            {
                LetterEditor.Close();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape)) LetterEditor.Close();
        }
    }

    // TMP sizes the caret from font ascent/descent, which is much taller than Arabella's visible
    // letters. Re-anchor the generated quad to the baseline and cap height of the active line.
    [HarmonyPatch(typeof(TMP_InputField), "OnFillVBO")]
    internal static class LetterCaretAlignmentPatch
    {
        private static void Postfix(TMP_InputField __instance, Mesh vbo)
        {
            if (!LetterEditor.IsLetterInput(__instance)) return;
            if (__instance.selectionAnchorPosition != __instance.selectionFocusPosition) return;
            if (vbo == null || vbo.vertexCount != 4) return;

            TMP_Text text = __instance.textComponent;
            if (text == null || text.font == null) return;

            TMP_TextInfo textInfo = text.textInfo;
            bool hasBaseline = false;
            float baseline = 0f;

            if (textInfo != null && textInfo.characterInfo != null && textInfo.characterCount > 0)
            {
                int characterIndex = Mathf.Clamp(__instance.caretPosition, 0, textInfo.characterInfo.Length - 1);
                int lineNumber = textInfo.characterInfo[characterIndex].lineNumber;
                if (lineNumber >= 0 && lineNumber < textInfo.lineCount)
                {
                    baseline = textInfo.lineInfo[lineNumber].baseline;
                    hasBaseline = true;
                }
            }

            TMP_Text placeholder = __instance.placeholder as TMP_Text;
            if (!hasBaseline && placeholder != null && placeholder.textInfo != null && placeholder.textInfo.lineCount > 0)
            {
                baseline = placeholder.textInfo.lineInfo[0].baseline;
                hasBaseline = true;
            }

            if (!hasBaseline) return;

            float fontScale = text.font.faceInfo.scale;
            float pointScale = text.fontSize / text.font.faceInfo.pointSize * fontScale;
            float capHeight = text.font.faceInfo.capLine * pointScale;
            if (capHeight <= 0.01f)
            {
                capHeight = text.font.faceInfo.ascentLine * pointScale * 0.8f;
            }

            float top = baseline + capHeight;
            Vector3[] vertices = vbo.vertices;
            vertices[0].y = baseline;
            vertices[1].y = top;
            vertices[2].y = top;
            vertices[3].y = baseline;
            vbo.vertices = vertices;
        }
    }

    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UseItem))]
    internal static class LetterUsePatch
    {
        private static bool Prefix(Humanoid __instance, Inventory inventory, ItemDrop.ItemData item, bool fromInventoryGui)
        {
            if (!fromInventoryGui || !( __instance is Player player) || player != Player.m_localPlayer) return true;
            if (!LetterItem.IsLetter(item)) return true;

            Inventory source = inventory != null ? inventory : player.GetInventory();
            if (source != player.GetInventory()) return true;

            LetterEditor.Open(item, source);
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "Update")]
    internal static class LetterInventoryInputPatch
    {
        private static bool Prefix()
        {
            return !LetterEditor.IsOpen;
        }
    }
}