using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RavenCouriers.Items
{
    // A medieval courier scroll editor and reader. A letter is a physical item, so its text,
    // wax color, emblem, and signature save onto that item and follow normal inventory, container,
    // drop, and world-save paths.
    internal static class LetterEditor
    {
        private const float PaperWidth = 780f;
        private const float PaperHeight = 620f;
        private const float PaperCenterY = 28f;
        private const float RollWidth = 852f;
        private const float RollHeight = 76f;
        private const float TopRollCenterY = 334f;
        private const float BottomRollCenterY = -278f;
        private const float TrayWidth = 820f;
        private const float TrayHeight = 58f;
        private const float TrayCenterY = -356f;

        private const float BodyWidth = 656f;
        private const float BodyHeight = 356f;
        private const float BodyFontSize = 40f;
        private const float TitleFontSize = 52f;
        private const float SignatureFontSize = 34f;
        private const float SealSize = 68f;

        private static readonly Color InkColor = new Color32(43, 29, 18, 255);
        private static readonly Color MutedInkColor = new Color32(91, 64, 36, 255);
        private static readonly Color TrayMutedColor = new Color32(204, 182, 138, 255);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private static GameObject _root;
        private static GameObject _inputObject;
        private static TMP_InputField _input;
        private static ItemDrop.ItemData _item;
        private static Inventory _sourceInventory;
        private static bool _open;
        private static bool _readOnly;
        private static bool _blockedInput;
        private static bool _restoreCursor;
        private static CursorLockMode _previousCursorLock;
        private static bool _previousCursorVisible;
        private static TMP_FontAsset _letterFont;
        private static GameObject _sealButton;
        private static GameObject _sealObject;
        private static GameObject _sealTails;
        private static GameObject _colorPickerButton;
        private static GameObject _emblemPickerButton;
        private static Text _sealButtonLabel;
        private static Text _colorPickerLabel;
        private static Text _emblemPickerLabel;
        private static Text _sealStatus;
        private static TextMeshProUGUI _signatureText;
        private static TextMeshProUGUI _titleLabel;
        private static bool _sealConfirmPending;
        private static GameObject _copyLetterButton;
        private static GameObject _lockButton;
        private static Text _lockButtonLabel;
        private static Pieces.WallParchment _wallParchment;
        private static bool _wallHasAccess;
        private static string _wallPendingSealColor = WaxSealCatalog.DefaultColorId;
        private static string _wallPendingSealEmblem = WaxSealCatalog.DefaultEmblemId;
        private static string _wallStatusMessage = "";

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
            _sealTails = null;
            _colorPickerButton = null;
            _emblemPickerButton = null;
            _sealButtonLabel = null;
            _colorPickerLabel = null;
            _emblemPickerLabel = null;
            _sealStatus = null;
            _signatureText = null;
            _titleLabel = null;
            _copyLetterButton = null;
            _lockButton = null;
            _lockButtonLabel = null;
            _wallParchment = null;
            _wallHasAccess = false;
            _wallPendingSealColor = WaxSealCatalog.DefaultColorId;
            _wallPendingSealEmblem = WaxSealCatalog.DefaultEmblemId;
            _wallStatusMessage = "";
            _sealConfirmPending = false;
            _blockedInput = false;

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
            if (item == null) return;

            _wallParchment = null;
            _wallHasAccess = false;
            _wallStatusMessage = "";
            _item = item;
            _sourceInventory = sourceInventory;
            _sealConfirmPending = false;
            Player player = Player.m_localPlayer;
            _readOnly = player == null || sourceInventory == null || sourceInventory != player.GetInventory() || LetterItem.IsSealed(item);

            _input.characterLimit = LetterItem.MaxCharacters;
            _input.text = LetterItem.GetText(item);
            _input.readOnly = _readOnly;

            ShowPanel(!_readOnly);
            RefreshSealState();
        }

        internal static void OpenWallParchment(Pieces.WallParchment wall)
        {
            if (_root == null)
            {
                Plugin.Error("The letter editor is not built yet.");
                return;
            }
            if (wall == null) return;

            _item = null;
            _sourceInventory = null;
            _wallParchment = wall;
            _sealConfirmPending = false;
            _wallHasAccess = wall.HasBuildAccess(false);
            bool locked = wall.IsLocked();
            _readOnly = locked || !_wallHasAccess;
            _wallPendingSealColor = wall.GetSealColorId();
            _wallPendingSealEmblem = wall.GetSealEmblemId();
            _wallStatusMessage = "";

            _input.characterLimit = Pieces.WallParchment.MaxTextLength;
            _input.text = wall.GetText();
            _input.readOnly = _readOnly;

            ShowPanel(!_readOnly);
            RefreshSealState();
        }

        private static void ShowPanel(bool activateInput)
        {
            if (!_open)
            {
                _previousCursorLock = Cursor.lockState;
                _previousCursorVisible = Cursor.visible;
                _restoreCursor = true;
                _blockedInput = !Coop.CoopPanel.IsOpen;
                if (_blockedInput) GUIManager.BlockInput(true);
            }

            _open = true;
            _root.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (activateInput)
            {
                _input.ActivateInputField();
                _input.MoveTextEnd(false);
            }
        }

        internal static void Close()
        {
            if (!_open) return;

            SaveCurrentText();
            _open = false;
            if (_input != null) _input.DeactivateInputField();
            if (_root != null) _root.SetActive(false);
            if (_blockedInput && !Coop.CoopPanel.IsOpen) GUIManager.BlockInput(false);
            _blockedInput = false;

            if (_restoreCursor)
            {
                Cursor.lockState = _previousCursorLock;
                Cursor.visible = _previousCursorVisible;
                _restoreCursor = false;
            }

            _item = null;
            _sourceInventory = null;
            _wallParchment = null;
            _wallHasAccess = false;
            _wallStatusMessage = "";
            _sealConfirmPending = false;
        }

        private static void SaveCurrentText()
        {
            if (_input == null) return;
            if (_wallParchment != null)
            {
                if (!_readOnly) _wallParchment.SaveText(_input.text);
                return;
            }
            if (_item == null || _readOnly) return;
            LetterItem.SetText(_item, _input.text);
        }

        private static void EnsureAssets()
        {
            if (_letterFont == null) _letterFont = ParchmentFontProvider.GetLetterFont();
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
            dim.color = new Color(0.039f, 0.027f, 0.019f, 0.78f);
            dim.raycastTarget = true;

            _root.AddComponent<LetterEditorRuntime>();

            // Soft desk shadow under the scroll.
            CreateImage("ScrollShadow", _root.transform, Center, Center,
                new Vector2(8f, PaperCenterY - 8f), new Vector2(PaperWidth + 24f, PaperHeight + 56f),
                new Color(0f, 0f, 0f, 0.56f), null);

            // Main unrolled deckled parchment sheet.
            GameObject paper = CreateImage("LetterPaper", _root.transform, Center, Center,
                new Vector2(0f, PaperCenterY), new Vector2(PaperWidth, PaperHeight),
                Color.white, LetterArtProvider.GetScrollSheetSprite());

            // Top and bottom curled parchment rolls framing the sheet.
            CreateImage("ScrollTopRoll", _root.transform, Center, Center,
                new Vector2(0f, TopRollCenterY), new Vector2(RollWidth, RollHeight),
                Color.white, LetterArtProvider.GetScrollRollSprite());
            CreateImage("ScrollBottomRoll", _root.transform, Center, Center,
                new Vector2(0f, BottomRollCenterY), new Vector2(RollWidth, RollHeight),
                Color.white, LetterArtProvider.GetScrollRollSprite());

            // Stationery header.
            CreateLabel(gui, "LetterKicker", "RAVEN COURIER", paper.transform,
                new Vector2(62f, -46f), 280f, 22f, gui.NorseBold, 15, MutedInkColor, TextAnchor.UpperLeft);
            _titleLabel = CreateTMPLabel("LetterTitle", "A Letter", paper.transform,
                new Vector2(58f, -70f), new Vector2(360f, 54f), TitleFontSize, InkColor);
            CreateLabel(gui, "LetterHint", "By raven, across the lands", paper.transform,
                new Vector2(442f, -84f), 210f, 24f, gui.AveriaSerif, 14, MutedInkColor, TextAnchor.UpperRight);
            CreateImage("LetterCrest", paper.transform, TopLeft, TopLeft,
                new Vector2(666f, -54f), new Vector2(54f, 54f),
                Color.white, LetterArtProvider.GetRavenCrestSprite());

            BuildInput(paper.transform);

            // Signature and sculpted wax seal over twin ribbon tails on the bottom-right of the scroll.
            _signatureText = CreateTMPLabel("LetterSignature", "", paper.transform,
                new Vector2(62f, -504f), new Vector2(562f, 46f), SignatureFontSize, InkColor);
            _signatureText.alignment = TextAlignmentOptions.BottomRight;
            _signatureText.overflowMode = TextOverflowModes.Ellipsis;

            _sealTails = CreateImage("LetterSealTails", paper.transform, TopLeft, TopLeft,
                new Vector2(644f, -522f), new Vector2(44f, 64f),
                Color.white, LetterArtProvider.GetRibbonTailsSprite());

            _sealObject = ParchmentFontProvider.CreateSealObject(
                paper.transform,
                new Vector2(632f, -490f),
                ParchmentFontProvider.DefaultWaxColor,
                "RC",
                ParchmentFontProvider.DefaultMarkColor,
                SealSize);

            BuildControlTray(gui);

            _root.SetActive(false);
        }

        private static void BuildControlTray(GUIManager gui)
        {
            GameObject tray = CreateImage("LetterControlTray", _root.transform, Center, Center,
                new Vector2(0f, TrayCenterY), new Vector2(TrayWidth, TrayHeight),
                Color.white, BookArtProvider.GetTraySprite());
            tray.GetComponent<Image>().raycastTarget = true;

            _sealStatus = CreateLabel(gui, "LetterSealStatus", "", tray.transform,
                new Vector2(18f, -12f), 282f, 34f, gui.AveriaSerif, 13, TrayMutedColor, TextAnchor.MiddleLeft);

            _colorPickerButton = CreateTrayButton(gui, "RavenCouriersWaxColorPicker", "Wax: Crimson",
                tray.transform, new Vector2(308f, -11f), new Vector2(118f, 36f), 13, CycleSealColor);
            _colorPickerLabel = _colorPickerButton.GetComponentInChildren<Text>();

            _emblemPickerButton = CreateTrayButton(gui, "RavenCouriersWaxEmblemPicker", "Mark: RC",
                tray.transform, new Vector2(432f, -11f), new Vector2(118f, 36f), 13, CycleSealEmblem);
            _emblemPickerLabel = _emblemPickerButton.GetComponentInChildren<Text>();

            _sealButton = CreateTrayButton(gui, "RavenCouriersSealLetter", "Seal letter",
                tray.transform, new Vector2(558f, -11f), new Vector2(148f, 36f), 14, SealCurrentLetter);
            _sealButtonLabel = _sealButton.GetComponentInChildren<Text>();

            _copyLetterButton = CreateTrayButton(gui, "RavenCouriersCopyLetter", "Copy letter",
                tray.transform, new Vector2(308f, -11f), new Vector2(148f, 36f), 13, CopyFromHeldLetter);
            _lockButton = CreateTrayButton(gui, "RavenCouriersLockNotice", "Lock notice",
                tray.transform, new Vector2(466f, -11f), new Vector2(148f, 36f), 13, ToggleLockNotice);
            _lockButtonLabel = _lockButton.GetComponentInChildren<Text>();
            _copyLetterButton.SetActive(false);
            _lockButton.SetActive(false);

            CreateTrayButton(gui, "RavenCouriersLetterDone", "Done",
                tray.transform, new Vector2(714f, -11f), new Vector2(88f, 36f), 14, Close);
        }

        private static void BuildInput(Transform paper)
        {
            _inputObject = new GameObject("RavenCouriersLetterInput", typeof(RectTransform), typeof(Image));
            _inputObject.transform.SetParent(paper, false);
            SetRect(_inputObject.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft,
                new Vector2(62f, -142f), new Vector2(BodyWidth, BodyHeight));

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

        private static void CycleSealColor()
        {
            if (_item == null || _readOnly || LetterItem.IsSealed(_item)) return;
            _sealConfirmPending = false;
            string next = WaxSealCatalog.NextColorId(LetterItem.GetSealColorId(_item));
            LetterItem.SetSealColorId(_item, next);
            RefreshSealState();
        }

        private static void CycleSealEmblem()
        {
            if (_item == null || _readOnly || LetterItem.IsSealed(_item)) return;
            _sealConfirmPending = false;
            string next = WaxSealCatalog.NextEmblemId(LetterItem.GetSealEmblemId(_item));
            LetterItem.SetSealEmblemId(_item, next);
            RefreshSealState();
        }

        private static void RefreshSealState()
        {
            if (_wallParchment != null)
            {
                RefreshWallState();
                return;
            }

            if (_copyLetterButton != null) _copyLetterButton.SetActive(false);
            if (_lockButton != null) _lockButton.SetActive(false);
            if (_titleLabel != null)
            {
                _titleLabel.text = "A Letter";
                _titleLabel.fontSize = TitleFontSize;
            }

            bool sealedLetter = _item != null && LetterItem.IsSealed(_item);
            bool canSeal = _item != null && !_readOnly && !sealedLetter;

            if (_sealButton != null) _sealButton.SetActive(canSeal);
            if (_colorPickerButton != null) _colorPickerButton.SetActive(canSeal);
            if (_emblemPickerButton != null) _emblemPickerButton.SetActive(canSeal);
            if (_sealButtonLabel != null)
            {
                _sealButtonLabel.text = _sealConfirmPending ? "Confirm seal" : "Seal letter";
            }

            string colorId = _item != null ? LetterItem.GetSealColorId(_item) : WaxSealCatalog.DefaultColorId;
            string emblemId = _item != null ? LetterItem.GetSealEmblemId(_item) : WaxSealCatalog.DefaultEmblemId;
            WaxSealColor waxColor = WaxSealCatalog.GetColor(colorId);
            WaxSealEmblem waxEmblem = WaxSealCatalog.GetEmblem(emblemId);

            if (_colorPickerLabel != null) _colorPickerLabel.text = "Wax: " + waxColor.DisplayName;
            if (_emblemPickerLabel != null) _emblemPickerLabel.text = "Mark: " + waxEmblem.DisplayName;

            bool showSeal = sealedLetter || canSeal;
            if (_sealTails != null) _sealTails.SetActive(showSeal);
            if (_sealObject != null)
            {
                _sealObject.SetActive(showSeal);
                ParchmentFontProvider.UpdateSealObject(_sealObject, colorId, emblemId);
            }
            if (_signatureText != null)
            {
                _signatureText.text = sealedLetter ? LetterItem.SignatureLine(_item) : "";
            }

            if (sealedLetter)
            {
                string signer = LetterItem.GetSigner(_item);
                SetText(_sealStatus, string.IsNullOrWhiteSpace(signer) ? "Sealed letter" : $"Sealed by {signer}");
            }
            else if (_sealConfirmPending)
            {
                SetText(_sealStatus, "Sealing signs your name forever.");
            }
            else if (_readOnly)
            {
                SetText(_sealStatus, "Read-only view");
            }
            else
            {
                SetText(_sealStatus, "Draft. Choose wax and seal before sending.");
            }
        }

        private static void RefreshWallState()
        {
            if (_wallParchment == null) return;

            bool locked = _wallParchment.IsLocked();
            bool canEdit = _wallHasAccess && !locked;

            if (_sealButton != null) _sealButton.SetActive(false);
            if (_colorPickerButton != null) _colorPickerButton.SetActive(false);
            if (_emblemPickerButton != null) _emblemPickerButton.SetActive(false);

            if (_copyLetterButton != null)
            {
                _copyLetterButton.SetActive(canEdit && FindSealedLetter(Player.m_localPlayer) != null);
            }
            if (_lockButton != null)
            {
                _lockButton.SetActive(_wallHasAccess);
                if (_lockButtonLabel != null) _lockButtonLabel.text = locked ? "Unlock notice" : "Lock notice";
            }

            if (_titleLabel != null)
            {
                _titleLabel.text = _wallParchment.GetDisplayName();
                _titleLabel.fontSize = 36f;
            }

            string colorId = locked ? _wallParchment.GetSealColorId() : _wallPendingSealColor;
            string emblemId = locked ? _wallParchment.GetSealEmblemId() : _wallPendingSealEmblem;
            string signer = locked ? _wallParchment.GetSigner() : "";

            bool showSeal = locked || canEdit;
            if (_sealTails != null) _sealTails.SetActive(showSeal);
            if (_sealObject != null)
            {
                _sealObject.SetActive(showSeal);
                ParchmentFontProvider.UpdateSealObject(_sealObject, colorId, emblemId);
            }
            if (_signatureText != null) _signatureText.text = signer;

            if (!string.IsNullOrEmpty(_wallStatusMessage))
            {
                SetText(_sealStatus, _wallStatusMessage);
            }
            else if (locked)
            {
                SetText(_sealStatus, string.IsNullOrWhiteSpace(signer) ? "Locked notice" : $"Signed by {signer}");
            }
            else if (_readOnly)
            {
                SetText(_sealStatus, "Read-only view");
            }
            else
            {
                SetText(_sealStatus, "Posted notice. Lock to sign your name.");
            }
        }

        private static ItemDrop.ItemData FindSealedLetter(Player player)
        {
            if (player == null) return null;
            Inventory inventory = player.GetInventory();
            if (inventory == null) return null;

            foreach (ItemDrop.ItemData item in inventory.GetAllItems())
            {
                if (LetterItem.IsLetter(item) && LetterItem.IsSealed(item)
                    && !string.IsNullOrWhiteSpace(LetterItem.GetText(item)))
                {
                    return item;
                }
            }
            return null;
        }

        private static void CopyFromHeldLetter()
        {
            if (_wallParchment == null || _readOnly) return;

            ItemDrop.ItemData letter = FindSealedLetter(Player.m_localPlayer);
            if (letter == null)
            {
                _wallStatusMessage = "No sealed letter in your inventory.";
                RefreshSealState();
                return;
            }

            string body = Pieces.WallParchment.ClampText(LetterItem.GetText(letter));
            _input.text = body;
            _wallPendingSealColor = LetterItem.GetSealColorId(letter);
            _wallPendingSealEmblem = LetterItem.GetSealEmblemId(letter);
            _wallParchment.SaveText(body);

            string signer = LetterItem.GetSigner(letter);
            _wallStatusMessage = string.IsNullOrWhiteSpace(signer)
                ? "Copied the letter."
                : $"Copied the letter from {signer}.";
            RefreshSealState();
        }

        private static void ToggleLockNotice()
        {
            if (_wallParchment == null || !_wallHasAccess) return;

            if (_wallParchment.IsLocked())
            {
                _wallParchment.SetLocked(false, "", _wallPendingSealColor, _wallPendingSealEmblem);
                _readOnly = false;
                if (_input != null)
                {
                    _input.readOnly = false;
                    _input.ActivateInputField();
                    _input.MoveTextEnd(false);
                }
                _wallStatusMessage = "Notice unlocked for editing.";
                RefreshSealState();
                return;
            }

            Player player = Player.m_localPlayer;
            string signer = player != null ? player.GetPlayerName() : "";
            if (string.IsNullOrWhiteSpace(signer))
            {
                _wallStatusMessage = "Your character name is not available yet.";
                RefreshSealState();
                return;
            }

            string body = _input != null ? _input.text : _wallParchment.GetText();
            _wallParchment.SaveText(body);
            _wallParchment.SetLocked(true, signer, _wallPendingSealColor, _wallPendingSealEmblem);
            _readOnly = true;
            if (_input != null)
            {
                _input.readOnly = true;
                _input.DeactivateInputField();
            }
            _wallStatusMessage = "";
            RefreshSealState();
        }

        private static void SetText(Text target, string value)
        {
            if (target != null) target.text = value;
        }

        private static void OnTextChanged(string value)
        {
            if (_readOnly) return;
            if (_wallParchment != null)
            {
                _wallStatusMessage = "";
                return;
            }
            if (_item == null) return;
            _sealConfirmPending = false;
            LetterItem.SetText(_item, value);
        }

        private static GameObject CreateImage(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, Color color, Sprite sprite)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(parent, false);
            SetRect(panel.GetComponent<RectTransform>(), anchor, pivot, anchor, position, size);
            Image image = panel.GetComponent<Image>();
            image.color = color;
            image.sprite = sprite;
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

        private static GameObject CreateTrayButton(GUIManager gui, string name, string label, Transform parent,
            Vector2 position, Vector2 size, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            GameObject buttonObject = gui.CreateButton(label, parent, TopLeft, TopLeft, position, size.x, size.y);
            buttonObject.name = name;
            buttonObject.transform.SetParent(parent, false);
            SetRect(buttonObject.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, position, size);

            Button button = buttonObject.GetComponent<Button>();
            if (button != null)
            {
                gui.ApplyButtonStyle(button, fontSize);
                if (onClick != null) button.onClick.AddListener(onClick);
            }
            return buttonObject;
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
            if (!LetterEditor.IsLetterInput(__instance)
                && !ParchmentFontProvider.IsArabellaFont(__instance.textComponent?.font))
            {
                return;
            }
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
            if (!fromInventoryGui || !(__instance is Player player) || player != Player.m_localPlayer) return true;
            if (!LetterItem.IsLetter(item)) return true;

            Inventory source = inventory != null ? inventory : player.GetInventory();
            LetterEditor.Open(item, source);
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "OnRightClickItem")]
    internal static class LetterContainerRightClickPatch
    {
        private static bool Prefix(InventoryGrid grid, ItemDrop.ItemData item)
        {
            if (item == null || !LetterItem.IsLetter(item)) return true;
            Player player = Player.m_localPlayer;
            if (player == null) return true;

            Inventory source = grid != null ? grid.GetInventory() : null;
            if (source == player.GetInventory()) return true;

            LetterEditor.Open(item, source);
            return false;
        }
    }

    [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetTooltip), typeof(int))]
    internal static class LetterTooltipPatch
    {
        private static void Postfix(ItemDrop.ItemData __instance, ref string __result)
        {
            if (__instance == null || !LetterItem.IsLetter(__instance)) return;

            var sb = new StringBuilder(__result ?? "");
            if (LetterItem.IsSealed(__instance))
            {
                WaxSealColor color = WaxSealCatalog.GetColor(LetterItem.GetSealColorId(__instance));
                WaxSealEmblem emblem = WaxSealCatalog.GetEmblem(LetterItem.GetSealEmblemId(__instance));
                string signer = LetterItem.GetSigner(__instance);
                sb.Append("\n\n<color=#e0c48c>Sealed Letter</color>");
                sb.Append($"\nWax: {color.DisplayName} ({emblem.DisplayName})");
                if (!string.IsNullOrWhiteSpace(signer)) sb.Append("\nSigned by ").Append(signer);
            }
            else
            {
                sb.Append("\n\nUnsealed draft");
            }

            string text = LetterItem.GetText(__instance);
            if (!string.IsNullOrWhiteSpace(text))
            {
                string preview = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
                if (preview.Length > 48) preview = preview.Substring(0, 45).TrimEnd() + "...";
                sb.Append("\n\"").Append(preview).Append('"');
            }
            __result = sb.ToString();
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "Update")]
    internal static class LetterInventoryInputPatch
    {
        private static bool Prefix()
        {
            return !LetterEditor.IsOpen && !BookEditor.IsOpen;
        }
    }
}
