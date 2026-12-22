using System;
using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RavenCouriers.Items
{
    // A leather-and-brass open-tome reader and editor for RC_Book.
    // Displays two vellum pages side by side with a curved spine gutter, silk bookmark,
    // colophon end-leaf on odd-page spreads, and a compact leather control tray below.
    internal static class BookEditor
    {
        private const float CoverWidth = 1080f;
        private const float CoverHeight = 700f;
        private const float CoverCenterY = 32f;
        private const float SpreadWidth = 1016f;
        private const float SpreadHeight = 636f;
        private const float TrayWidth = 1080f;
        private const float TrayHeight = 60f;
        private const float TrayCenterY = -362f;

        private const float LeftPageX = 52f;
        private const float RightPageX = 544f;
        private const float PageContentWidth = 420f;
        private const float HeaderY = -34f;
        private const float BodyY = -112f;
        private const float BodyHeight = 448f;
        private const float FolioY = -576f;

        private const float TitleFontSize = 36f;
        private const float BodyFontSize = 32f;
        private const float AuthorFontSize = 26f;

        private static readonly Color InkColor = new Color32(43, 29, 18, 255);
        private static readonly Color MutedInkColor = new Color32(91, 64, 36, 255);
        private static readonly Color TrayTextColor = new Color32(236, 218, 178, 255);
        private static readonly Color TrayMutedColor = new Color32(204, 182, 138, 255);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private static GameObject _root;
        private static TMP_InputField _titleInput;
        private static TMP_InputField _leftBodyInput;
        private static TMP_InputField _rightBodyInput;
        private static GameObject _rightPageGroup;
        private static GameObject _colophonGroup;
        private static Text _leftFolioText;
        private static Text _rightFolioText;
        private static TextMeshProUGUI _rightHeaderAuthor;
        private static Text _rightHeaderDraft;
        private static GameObject _rightHeaderSeal;
        private static TextMeshProUGUI _colophonTitle;
        private static Text _colophonSubtitle;
        private static GameObject _colophonSeal;
        private static GameObject _colophonAddButton;

        private static Button _prevSpreadButton;
        private static Button _nextSpreadButton;
        private static Text _spreadLabel;
        private static GameObject _addPageButton;
        private static GameObject _deletePageButton;
        private static Text _deletePageLabel;
        private static GameObject _bindButton;
        private static Text _bindButtonLabel;
        private static Text _statusText;

        private static ItemDrop.ItemData _item;
        private static Inventory _sourceInventory;
        private static BookDocument _book;
        private static int _spread;
        private static int _activePageIndex;
        private static bool _open;
        private static bool _readOnly;
        private static bool _bindConfirmPending;
        private static bool _deleteConfirmPending;
        private static bool _suppressInputCallbacks;
        private static bool _blockedInput;
        private static bool _restoreCursor;
        private static CursorLockMode _previousCursorLock;
        private static bool _previousCursorVisible;

        internal static bool IsOpen => _open;

        internal static bool IsBookInput(TMP_InputField input) =>
            input != null && (input == _titleInput || input == _leftBodyInput || input == _rightBodyInput);

        internal static bool HasFocusedInput() =>
            (_titleInput != null && _titleInput.isFocused)
            || (_leftBodyInput != null && _leftBodyInput.isFocused)
            || (_rightBodyInput != null && _rightBodyInput.isFocused);

        internal static void OnCustomGUIAvailable()
        {
            if (_open) Close();
            _root = null;
            _titleInput = null;
            _leftBodyInput = null;
            _rightBodyInput = null;
            _rightPageGroup = null;
            _colophonGroup = null;
            _leftFolioText = null;
            _rightFolioText = null;
            _rightHeaderAuthor = null;
            _rightHeaderDraft = null;
            _rightHeaderSeal = null;
            _colophonTitle = null;
            _colophonSubtitle = null;
            _colophonSeal = null;
            _colophonAddButton = null;
            _prevSpreadButton = null;
            _nextSpreadButton = null;
            _spreadLabel = null;
            _addPageButton = null;
            _deletePageButton = null;
            _deletePageLabel = null;
            _bindButton = null;
            _bindButtonLabel = null;
            _statusText = null;
            _item = null;
            _sourceInventory = null;
            _book = null;
            _bindConfirmPending = false;
            _deleteConfirmPending = false;
            _blockedInput = false;

            if (GUIManager.Instance == null || GUIManager.CustomGUIFront == null) return;
            Build();
        }

        internal static void Open(ItemDrop.ItemData item, Inventory sourceInventory)
        {
            if (_root == null)
            {
                Plugin.Error("The book editor is not built yet.");
                return;
            }
            if (item == null || !BookItem.IsBook(item)) return;

            _item = item;
            _sourceInventory = sourceInventory;
            _book = BookItem.ReadDocument(item);
            _spread = 0;
            _activePageIndex = 0;
            _bindConfirmPending = false;
            _deleteConfirmPending = false;

            Player player = Player.m_localPlayer;
            _readOnly = player == null || sourceInventory == null || sourceInventory != player.GetInventory() || _book.IsBound;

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

            RefreshSpread();

            if (!_readOnly && _leftBodyInput != null)
            {
                _leftBodyInput.ActivateInputField();
                _leftBodyInput.MoveTextEnd(false);
            }
        }

        internal static void Close()
        {
            if (!_open) return;

            PersistBook();
            _open = false;

            if (_titleInput != null) _titleInput.DeactivateInputField();
            if (_leftBodyInput != null) _leftBodyInput.DeactivateInputField();
            if (_rightBodyInput != null) _rightBodyInput.DeactivateInputField();
            if (_root != null) _root.SetActive(false);

            if (_blockedInput && !Coop.CoopPanel.IsOpen)
            {
                GUIManager.BlockInput(false);
            }
            _blockedInput = false;

            if (_restoreCursor)
            {
                Cursor.lockState = _previousCursorLock;
                Cursor.visible = _previousCursorVisible;
                _restoreCursor = false;
            }

            _item = null;
            _sourceInventory = null;
            _book = null;
            _bindConfirmPending = false;
            _deleteConfirmPending = false;
        }

        private static void Build()
        {
            GUIManager gui = GUIManager.Instance;
            TMP_FontAsset arabella = ParchmentFontProvider.GetLetterFont();

            _root = new GameObject("RavenCouriersBookEditor", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rootRect = _root.GetComponent<RectTransform>();
            rootRect.SetParent(GUIManager.CustomGUIFront.transform, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image dim = _root.GetComponent<Image>();
            dim.color = new Color(0.039f, 0.027f, 0.019f, 0.80f);
            dim.raycastTarget = true;
            _root.AddComponent<BookEditorRuntime>();

            // Drop shadow under the open tome.
            CreateImage("BookShadow", _root.transform, Center, Center, new Vector2(8f, CoverCenterY - 10f),
                new Vector2(CoverWidth + 24f, CoverHeight + 24f), new Color(0f, 0f, 0f, 0.58f), null);

            // Silk bookmark ribbon hanging below the spine.
            CreateImage("BookRibbon", _root.transform, Center, Center,
                new Vector2(22f, CoverCenterY - CoverHeight * 0.5f - 28f),
                new Vector2(38f, 176f), Color.white, BookArtProvider.GetRibbonSprite());

            // Mahogany leather hardcover.
            GameObject cover = CreateImage("BookCover", _root.transform, Center, Center,
                new Vector2(0f, CoverCenterY), new Vector2(CoverWidth, CoverHeight),
                Color.white, BookArtProvider.GetCoverSprite());

            // Right-edge brass clasp tongue.
            CreateImage("BookClasp", cover.transform, Center, Center,
                new Vector2(CoverWidth * 0.5f + 16f, 0f), new Vector2(46f, 108f),
                Color.white, BookArtProvider.GetClaspSprite());

            // Four burnished brass corner brackets.
            AddCornerBracket(cover.transform, new Vector2(-CoverWidth * 0.5f + 46f, CoverHeight * 0.5f - 46f), 1f, 1f);
            AddCornerBracket(cover.transform, new Vector2(CoverWidth * 0.5f - 46f, CoverHeight * 0.5f - 46f), -1f, 1f);
            AddCornerBracket(cover.transform, new Vector2(-CoverWidth * 0.5f + 46f, -CoverHeight * 0.5f + 46f), 1f, -1f);
            AddCornerBracket(cover.transform, new Vector2(CoverWidth * 0.5f - 46f, -CoverHeight * 0.5f + 46f), -1f, -1f);

            // Double-page vellum spread inside the leather cover.
            GameObject spread = CreateImage("BookSpread", cover.transform, Center, Center,
                Vector2.zero, new Vector2(SpreadWidth, SpreadHeight),
                Color.white, BookArtProvider.GetSpreadSprite());

            BuildLeftPage(gui, spread.transform, arabella);
            BuildRightPage(gui, spread.transform, arabella);
            BuildControlTray(gui);

            _root.SetActive(false);
        }

        private static void AddCornerBracket(Transform parent, Vector2 position, float scaleX, float scaleY)
        {
            GameObject corner = CreateImage("BrassCorner", parent, Center, Center, position,
                new Vector2(96f, 96f), Color.white, BookArtProvider.GetCornerBracketSprite());
            corner.transform.localScale = new Vector3(scaleX, scaleY, 1f);
        }

        private static void BuildLeftPage(GUIManager gui, Transform spread, TMP_FontAsset arabella)
        {
            _titleInput = CreateTMPInput("BookTitleInput", spread,
                new Vector2(LeftPageX, HeaderY), new Vector2(PageContentWidth, 54f),
                arabella, TitleFontSize, TextAlignmentOptions.Center, TMP_InputField.LineType.SingleLine,
                BookDocument.MaxTitleCharacters, "Title your book...", OnTitleChanged, null);

            _leftBodyInput = CreateTMPInput("BookLeftPageInput", spread,
                new Vector2(LeftPageX, BodyY), new Vector2(PageContentWidth, BodyHeight),
                arabella, BodyFontSize, TextAlignmentOptions.TopLeft, TMP_InputField.LineType.MultiLineNewline,
                BookDocument.MaxCharsPerPage, "Write on this page...", OnLeftBodyChanged, () => SetActivePage(_spread * 2));

            _leftFolioText = CreateLegacyLabel(gui, "LeftFolio", "", spread,
                new Vector2(LeftPageX, FolioY), PageContentWidth, 26f, gui.AveriaSerif, 14,
                MutedInkColor, TextAnchor.MiddleCenter);
        }

        private static void BuildRightPage(GUIManager gui, Transform spread, TMP_FontAsset arabella)
        {
            _rightHeaderAuthor = CreateTMPLabel("RightHeaderAuthor", "", spread,
                new Vector2(RightPageX, HeaderY + 2f), new Vector2(PageContentWidth - 46f, 44f),
                arabella, AuthorFontSize, MutedInkColor, TextAlignmentOptions.MidlineLeft);

            _rightHeaderDraft = CreateLegacyLabel(gui, "RightHeaderDraft", "", spread,
                new Vector2(RightPageX, HeaderY - 8f), PageContentWidth, 34f, gui.AveriaSerif, 14,
                MutedInkColor, TextAnchor.MiddleCenter);

            _rightHeaderSeal = ParchmentFontProvider.CreateSealObject(
                spread,
                new Vector2(RightPageX + PageContentWidth - 40f, HeaderY - 4f),
                ParchmentFontProvider.DefaultWaxColor,
                "RV",
                ParchmentFontProvider.DefaultMarkColor,
                38f);
            ParchmentFontProvider.UpdateSealObject(_rightHeaderSeal, "gold", "raven");

            _rightPageGroup = new GameObject("RightPageContent", typeof(RectTransform));
            _rightPageGroup.transform.SetParent(spread, false);
            RectTransform rightRect = _rightPageGroup.GetComponent<RectTransform>();
            rightRect.anchorMin = Vector2.zero;
            rightRect.anchorMax = Vector2.one;
            rightRect.offsetMin = Vector2.zero;
            rightRect.offsetMax = Vector2.zero;

            _rightBodyInput = CreateTMPInput("BookRightPageInput", _rightPageGroup.transform,
                new Vector2(RightPageX, BodyY), new Vector2(PageContentWidth, BodyHeight),
                arabella, BodyFontSize, TextAlignmentOptions.TopLeft, TMP_InputField.LineType.MultiLineNewline,
                BookDocument.MaxCharsPerPage, "Continue writing here...", OnRightBodyChanged, () => SetActivePage(_spread * 2 + 1));

            _rightFolioText = CreateLegacyLabel(gui, "RightFolio", "", _rightPageGroup.transform,
                new Vector2(RightPageX, FolioY), PageContentWidth, 26f, gui.AveriaSerif, 14,
                MutedInkColor, TextAnchor.MiddleCenter);

            // End-leaf colophon view when the book has an odd number of pages on the last spread.
            _colophonGroup = new GameObject("RightColophonGroup", typeof(RectTransform));
            _colophonGroup.transform.SetParent(spread, false);
            RectTransform colRect = _colophonGroup.GetComponent<RectTransform>();
            colRect.anchorMin = TopLeft;
            colRect.anchorMax = TopLeft;
            colRect.pivot = TopLeft;
            colRect.anchoredPosition = new Vector2(RightPageX, BodyY);
            colRect.sizeDelta = new Vector2(PageContentWidth, BodyHeight);

            CreateImage("ColophonMedallion", _colophonGroup.transform, TopLeft, TopLeft,
                new Vector2((PageContentWidth - 144f) * 0.5f, -54f), new Vector2(144f, 144f),
                Color.white, BookArtProvider.GetColophonSprite());

            _colophonTitle = CreateTMPLabel("ColophonTitle", "Finis", _colophonGroup.transform,
                new Vector2(16f, -218f), new Vector2(PageContentWidth - 32f, 54f),
                arabella, 40f, InkColor, TextAlignmentOptions.Center);

            _colophonSubtitle = CreateLegacyLabel(gui, "ColophonSubtitle", "", _colophonGroup.transform,
                new Vector2(16f, -276f), PageContentWidth - 32f, 44f, gui.AveriaSerif, 15,
                MutedInkColor, TextAnchor.UpperCenter);

            _colophonSeal = ParchmentFontProvider.CreateSealObject(
                _colophonGroup.transform,
                new Vector2((PageContentWidth - 58f) * 0.5f, -330f),
                ParchmentFontProvider.DefaultWaxColor,
                "RV",
                ParchmentFontProvider.DefaultMarkColor,
                58f);
            ParchmentFontProvider.UpdateSealObject(_colophonSeal, "gold", "raven");

            _colophonAddButton = CreateTrayButton(gui, "ColophonAddPage", "+ Add page", _colophonGroup.transform,
                new Vector2((PageContentWidth - 150f) * 0.5f, -332f), new Vector2(150f, 38f), 14, AddNewPage);
        }

        private static void BuildControlTray(GUIManager gui)
        {
            GameObject tray = CreateImage("BookControlTray", _root.transform, Center, Center,
                new Vector2(0f, TrayCenterY), new Vector2(TrayWidth, TrayHeight),
                Color.white, BookArtProvider.GetTraySprite());
            tray.GetComponent<Image>().raycastTarget = true;

            GameObject prev = CreateTrayButton(gui, "BookPrevSpread", "< Prev", tray.transform,
                new Vector2(18f, -12f), new Vector2(92f, 36f), 14, () => ChangeSpread(-1));
            _prevSpreadButton = prev.GetComponent<Button>();

            _spreadLabel = CreateLegacyLabel(gui, "BookSpreadLabel", "Page 1 of 1", tray.transform,
                new Vector2(116f, -12f), 144f, 36f, gui.AveriaSerif, 14,
                TrayTextColor, TextAnchor.MiddleCenter);

            GameObject next = CreateTrayButton(gui, "BookNextSpread", "Next >", tray.transform,
                new Vector2(266f, -12f), new Vector2(92f, 36f), 14, () => ChangeSpread(1));
            _nextSpreadButton = next.GetComponent<Button>();

            _addPageButton = CreateTrayButton(gui, "BookAddPage", "+ Page", tray.transform,
                new Vector2(378f, -12f), new Vector2(92f, 36f), 14, AddNewPage);

            _deletePageButton = CreateTrayButton(gui, "BookDeletePage", "Del p. 1", tray.transform,
                new Vector2(478f, -12f), new Vector2(106f, 36f), 13, DeleteActivePage);
            _deletePageLabel = _deletePageButton.GetComponentInChildren<Text>();

            _statusText = CreateLegacyLabel(gui, "BookStatus", "", tray.transform,
                new Vector2(594f, -12f), 240f, 36f, gui.AveriaSerif, 13,
                TrayMutedColor, TextAnchor.MiddleRight);

            _bindButton = CreateTrayButton(gui, "BookBindButton", "Bind book", tray.transform,
                new Vector2(842f, -12f), new Vector2(124f, 36f), 14, BindCurrentBook);
            _bindButtonLabel = _bindButton.GetComponentInChildren<Text>();

            CreateTrayButton(gui, "BookDoneButton", "Done", tray.transform,
                new Vector2(974f, -12f), new Vector2(88f, 36f), 14, Close);
        }

        private static void RefreshSpread()
        {
            if (_book == null) return;

            int totalSpreads = SpreadCount(_book.PageCount);
            _spread = Mathf.Clamp(_spread, 0, totalSpreads - 1);

            int leftIndex = _spread * 2;
            int rightIndex = leftIndex + 1;
            bool hasRightPage = rightIndex < _book.PageCount;

            if (_activePageIndex != leftIndex && (!hasRightPage || _activePageIndex != rightIndex))
            {
                _activePageIndex = leftIndex;
            }

            _suppressInputCallbacks = true;
            try
            {
                if (_titleInput != null)
                {
                    _titleInput.text = _book.Title;
                    _titleInput.readOnly = _readOnly;
                }

                if (_leftBodyInput != null)
                {
                    _leftBodyInput.text = _book.GetPage(leftIndex);
                    _leftBodyInput.readOnly = _readOnly;
                }

                if (_leftFolioText != null)
                {
                    _leftFolioText.text = $"\u00b7 {leftIndex + 1} \u00b7";
                }

                if (_rightPageGroup != null) _rightPageGroup.SetActive(hasRightPage);
                if (_colophonGroup != null) _colophonGroup.SetActive(!hasRightPage);

                if (hasRightPage)
                {
                    if (_rightBodyInput != null)
                    {
                        _rightBodyInput.text = _book.GetPage(rightIndex);
                        _rightBodyInput.readOnly = _readOnly;
                    }
                    if (_rightFolioText != null)
                    {
                        _rightFolioText.text = $"\u00b7 {rightIndex + 1} \u00b7";
                    }
                }
                else
                {
                    RefreshColophon();
                }
            }
            finally
            {
                _suppressInputCallbacks = false;
            }

            RefreshHeaderAndTray(totalSpreads, leftIndex, hasRightPage ? rightIndex : -1);
        }

        private static void RefreshColophon()
        {
            bool bound = _book != null && _book.IsBound;
            if (_colophonTitle != null)
            {
                _colophonTitle.text = bound ? "Finis" : "End of Draft";
            }
            if (_colophonSubtitle != null)
            {
                if (bound)
                {
                    string author = string.IsNullOrWhiteSpace(_book.Author) ? "Unknown" : _book.Author;
                    _colophonSubtitle.text = $"Bound by {author}\n{_book.PageCount} {(_book.PageCount == 1 ? "page" : "pages")}";
                }
                else if (_readOnly)
                {
                    _colophonSubtitle.text = "Unbound draft\n(Read-only view)";
                }
                else
                {
                    _colophonSubtitle.text = "Add another page or bind this book\nwhen you are ready to send it.";
                }
            }
            if (_colophonSeal != null) _colophonSeal.SetActive(bound);
            if (_colophonAddButton != null) _colophonAddButton.SetActive(!_readOnly && !bound && _book.PageCount < BookDocument.MaxPages);
        }

        private static void RefreshHeaderAndTray(int totalSpreads, int leftIndex, int rightIndex)
        {
            bool bound = _book != null && _book.IsBound;
            bool editable = !_readOnly && !bound;

            if (_rightHeaderAuthor != null)
            {
                _rightHeaderAuthor.gameObject.SetActive(bound);
                if (bound)
                {
                    string author = string.IsNullOrWhiteSpace(_book.Author) ? "Unknown" : _book.Author;
                    _rightHeaderAuthor.text = "By " + author;
                }
            }
            if (_rightHeaderSeal != null) _rightHeaderSeal.SetActive(bound);
            if (_rightHeaderDraft != null)
            {
                _rightHeaderDraft.gameObject.SetActive(!bound);
                if (!bound && _book != null)
                {
                    _rightHeaderDraft.text = $"Unbound Draft \u00b7 {_book.PageCount}/{BookDocument.MaxPages} pages";
                }
            }

            if (_prevSpreadButton != null) _prevSpreadButton.interactable = _spread > 0;
            if (_nextSpreadButton != null) _nextSpreadButton.interactable = _spread < totalSpreads - 1;
            if (_spreadLabel != null && _book != null)
            {
                _spreadLabel.text = rightIndex >= 0
                    ? $"Pages {leftIndex + 1}-{rightIndex + 1} of {_book.PageCount}"
                    : $"Page {leftIndex + 1} of {_book.PageCount}";
            }

            if (_addPageButton != null)
            {
                _addPageButton.SetActive(editable);
                Button btn = _addPageButton.GetComponent<Button>();
                if (btn != null) btn.interactable = _book != null && _book.PageCount < BookDocument.MaxPages;
            }

            if (_deletePageButton != null)
            {
                _deletePageButton.SetActive(editable);
                Button btn = _deletePageButton.GetComponent<Button>();
                if (btn != null) btn.interactable = _book != null && _book.PageCount > 1;
            }
            if (_deletePageLabel != null)
            {
                _deletePageLabel.text = _deleteConfirmPending
                    ? $"Confirm p.{_activePageIndex + 1}?"
                    : $"Del p. {_activePageIndex + 1}";
            }

            if (_bindButton != null) _bindButton.SetActive(editable);
            if (_bindButtonLabel != null)
            {
                _bindButtonLabel.text = _bindConfirmPending ? "Confirm bind" : "Bind book";
            }

            if (_statusText != null && _book != null)
            {
                if (bound)
                {
                    string author = string.IsNullOrWhiteSpace(_book.Author) ? "Unknown" : _book.Author;
                    _statusText.text = $"Bound by {author}";
                }
                else if (_readOnly)
                {
                    _statusText.text = "Read-only view";
                }
                else if (_bindConfirmPending)
                {
                    _statusText.text = "Binding locks all pages forever.";
                }
                else if (_deleteConfirmPending)
                {
                    _statusText.text = $"Click again to delete page {_activePageIndex + 1}.";
                }
                else
                {
                    _statusText.text = "Draft. Bind before sending by raven.";
                }
            }
        }

        private static void SetActivePage(int pageIndex)
        {
            if (_book == null) return;
            _activePageIndex = Mathf.Clamp(pageIndex, 0, _book.PageCount - 1);
            _deleteConfirmPending = false;
            if (_deletePageLabel != null) _deletePageLabel.text = $"Del p. {_activePageIndex + 1}";
        }

        internal static void ChangeSpread(int delta)
        {
            if (_book == null) return;
            PersistBook();
            _bindConfirmPending = false;
            _deleteConfirmPending = false;
            int totalSpreads = SpreadCount(_book.PageCount);
            int target = Mathf.Clamp(_spread + delta, 0, totalSpreads - 1);
            if (target == _spread) return;
            _spread = target;
            _activePageIndex = _spread * 2;
            RefreshSpread();
        }

        private static void AddNewPage()
        {
            if (_book == null || _readOnly || _book.IsBound) return;
            _bindConfirmPending = false;
            _deleteConfirmPending = false;

            if (!_book.AddPage())
            {
                if (_statusText != null) _statusText.text = $"Maximum {BookDocument.MaxPages} pages reached.";
                return;
            }

            int newPageIndex = _book.PageCount - 1;
            _spread = newPageIndex / 2;
            _activePageIndex = newPageIndex;
            PersistBook();
            RefreshSpread();

            TMP_InputField target = (newPageIndex % 2 == 0) ? _leftBodyInput : _rightBodyInput;
            if (target != null)
            {
                target.ActivateInputField();
                target.MoveTextEnd(false);
            }
        }

        private static void DeleteActivePage()
        {
            if (_book == null || _readOnly || _book.IsBound || _book.PageCount <= 1) return;
            _bindConfirmPending = false;

            int target = Mathf.Clamp(_activePageIndex, 0, _book.PageCount - 1);
            string content = _book.GetPage(target);
            if (!string.IsNullOrWhiteSpace(content) && !_deleteConfirmPending)
            {
                _deleteConfirmPending = true;
                RefreshSpread();
                return;
            }

            _deleteConfirmPending = false;
            if (!_book.DeletePage(target)) return;

            int newCount = _book.PageCount;
            _activePageIndex = Mathf.Clamp(target, 0, newCount - 1);
            _spread = Mathf.Clamp(_activePageIndex / 2, 0, SpreadCount(newCount) - 1);
            PersistBook();
            RefreshSpread();
        }

        private static void BindCurrentBook()
        {
            if (_book == null || _readOnly || _book.IsBound) return;
            _deleteConfirmPending = false;

            if (!_book.HasContent())
            {
                _bindConfirmPending = false;
                if (_statusText != null) _statusText.text = "Write on a page before binding.";
                return;
            }

            if (!_bindConfirmPending)
            {
                _bindConfirmPending = true;
                RefreshSpread();
                return;
            }

            Player player = Player.m_localPlayer;
            string author = player != null ? player.GetPlayerName() : "";
            if (string.IsNullOrWhiteSpace(author))
            {
                _bindConfirmPending = false;
                if (_statusText != null) _statusText.text = "Your character name is unavailable.";
                return;
            }

            if (!_book.Bind(author))
            {
                _bindConfirmPending = false;
                if (_statusText != null) _statusText.text = "Could not bind this book.";
                return;
            }

            PersistBook();
            _readOnly = true;
            _bindConfirmPending = false;
            if (_titleInput != null) _titleInput.DeactivateInputField();
            if (_leftBodyInput != null) _leftBodyInput.DeactivateInputField();
            if (_rightBodyInput != null) _rightBodyInput.DeactivateInputField();
            RefreshSpread();
        }

        private static void OnTitleChanged(string value)
        {
            if (_suppressInputCallbacks || _book == null || _readOnly) return;
            _bindConfirmPending = false;
            _deleteConfirmPending = false;
            _book.SetTitle(value);
            PersistBook();
        }

        private static void OnLeftBodyChanged(string value)
        {
            if (_suppressInputCallbacks || _book == null || _readOnly) return;
            _bindConfirmPending = false;
            _deleteConfirmPending = false;
            int index = _spread * 2;
            _activePageIndex = index;
            _book.SetPage(index, value);
            PersistBook();
        }

        private static void OnRightBodyChanged(string value)
        {
            if (_suppressInputCallbacks || _book == null || _readOnly) return;
            _bindConfirmPending = false;
            _deleteConfirmPending = false;
            int index = _spread * 2 + 1;
            _activePageIndex = index;
            _book.SetPage(index, value);
            PersistBook();
        }

        private static void PersistBook()
        {
            if (_item == null || _book == null || _readOnly) return;
            BookItem.WriteDocument(_item, _book);
        }

        private static int SpreadCount(int pageCount) => Math.Max(1, (pageCount + 1) / 2);

        private static GameObject CreateImage(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            SetRect(go.GetComponent<RectTransform>(), anchor, pivot, position, size);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            return go;
        }

        private static TMP_InputField CreateTMPInput(string name, Transform parent, Vector2 position, Vector2 size,
            TMP_FontAsset font, float fontSize, TextAlignmentOptions alignment, TMP_InputField.LineType lineType,
            int charLimit, string placeholderText, UnityEngine.Events.UnityAction<string> onChanged, Action onFocused)
        {
            var inputObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            inputObject.transform.SetParent(parent, false);
            SetRect(inputObject.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);

            Image hitArea = inputObject.GetComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;

            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(inputObject.transform, false);
            RectTransform viewport = textArea.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(4f, 6f);
            viewport.offsetMax = new Vector2(-4f, -4f);

            TextMeshProUGUI placeholder = CreateTMPText("Placeholder", textArea.transform, placeholderText,
                font, fontSize, new Color(MutedInkColor.r, MutedInkColor.g, MutedInkColor.b, 0.72f), alignment,
                lineType == TMP_InputField.LineType.SingleLine);
            TextMeshProUGUI text = CreateTMPText("Text", textArea.transform, "",
                font, fontSize, InkColor, alignment, lineType == TMP_InputField.LineType.SingleLine);

            TMP_InputField input = inputObject.AddComponent<TMP_InputField>();
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = font;
            input.pointSize = fontSize;
            input.lineType = lineType;
            input.characterLimit = charLimit;
            input.customCaretColor = true;
            input.caretColor = InkColor;
            input.caretWidth = 3;
            input.selectionColor = new Color(0.48f, 0.34f, 0.18f, 0.32f);
            if (onChanged != null) input.onValueChanged.AddListener(onChanged);
            if (onFocused != null)
            {
                input.onSelect.AddListener(_ => onFocused());
            }
            return input;
        }

        private static TextMeshProUGUI CreateTMPText(string name, Transform parent, string value, TMP_FontAsset font,
            float fontSize, Color color, TextAlignmentOptions alignment, bool singleLine)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = singleLine ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            text.overflowMode = singleLine ? TextOverflowModes.Ellipsis : TextOverflowModes.Truncate;
            text.richText = false;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static TextMeshProUGUI CreateTMPLabel(string name, string value, Transform parent,
            Vector2 position, Vector2 size, TMP_FontAsset font, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            SetRect(textObject.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static Text CreateLegacyLabel(GUIManager gui, string name, string value, Transform parent,
            Vector2 position, float width, float height, Font font, int fontSize, Color color, TextAnchor alignment)
        {
            GameObject textObject = gui.CreateText(value, parent, TopLeft, TopLeft, position,
                font, fontSize, color, false, Color.clear, width, height, false);
            textObject.name = name;
            textObject.transform.SetParent(parent, false);
            SetRect(textObject.GetComponent<RectTransform>(), TopLeft, TopLeft, position, new Vector2(width, height));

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
            SetRect(buttonObject.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);

            Button button = buttonObject.GetComponent<Button>();
            if (button != null)
            {
                gui.ApplyButtonStyle(button, fontSize);
                if (onClick != null) button.onClick.AddListener(onClick);
            }
            return buttonObject;
        }

        private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }

    internal sealed class BookEditorRuntime : MonoBehaviour
    {
        private void Update()
        {
            if (!BookEditor.IsOpen) return;

            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead())
            {
                BookEditor.Close();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                BookEditor.Close();
                return;
            }

            if (!BookEditor.HasFocusedInput())
            {
                if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.PageUp))
                {
                    BookEditor.ChangeSpread(-1);
                }
                else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.PageDown))
                {
                    BookEditor.ChangeSpread(1);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UseItem))]
    internal static class BookUsePatch
    {
        private static bool Prefix(Humanoid __instance, Inventory inventory, ItemDrop.ItemData item, bool fromInventoryGui)
        {
            if (!fromInventoryGui || !(__instance is Player player) || player != Player.m_localPlayer) return true;
            if (!BookItem.IsBook(item)) return true;

            Inventory source = inventory != null ? inventory : player.GetInventory();
            BookEditor.Open(item, source);
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "OnRightClickItem")]
    internal static class BookContainerRightClickPatch
    {
        private static bool Prefix(InventoryGrid grid, ItemDrop.ItemData item)
        {
            if (item == null || !BookItem.IsBook(item)) return true;
            Player player = Player.m_localPlayer;
            if (player == null) return true;

            Inventory source = grid != null ? grid.GetInventory() : null;
            if (source == player.GetInventory()) return true;

            BookEditor.Open(item, source);
            return false;
        }
    }

    [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetTooltip), typeof(int))]
    internal static class BookTooltipPatch
    {
        private static void Postfix(ItemDrop.ItemData __instance, ref string __result)
        {
            if (__instance == null || !BookItem.IsBook(__instance)) return;

            BookDocument doc = BookItem.ReadDocument(__instance);
            var sb = new StringBuilder(__result ?? "");
            sb.Append("\n\n<color=#e0c48c>").Append(doc.Title).Append("</color>");
            sb.Append("\nPages: ").Append(doc.PageCount);
            if (doc.IsBound && !string.IsNullOrWhiteSpace(doc.Author))
            {
                sb.Append("\nBound by ").Append(doc.Author);
            }
            else
            {
                sb.Append("\nUnbound draft");
            }
            __result = sb.ToString();
        }
    }
}
