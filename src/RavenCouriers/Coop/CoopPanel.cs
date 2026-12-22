using System;
using System.Collections.Generic;
using Jotunn.Managers;
using RavenCouriers.Flight;
using RavenCouriers.Items;
using RavenCouriers.Net;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RavenCouriers.Coop
{
    // The coop panel uses one calm, readable layout: player inventory on the left, sending on the right.
    // Inbox and inventory pages are real paged tile grids, not truncated text or fragile scroll views.
    internal static class CoopPanel
    {
        private const float PanelWidth = 960f;
        private const float PanelHeight = 900f;
        private const float TileSize = 84f;
        private const float TileGap = 12f;
        private const int Columns = 4;
        private const int PlayerRows = 5;
        private const int InboxRows = 2;
        private const int PlayerTilesPerPage = Columns * PlayerRows;
        private const int InboxTilesPerPage = Columns * InboxRows;
        private const float LeftX = 32f;
        private const float RightX = 440f;
        private const float GridWidth = Columns * TileSize + (Columns - 1) * TileGap;

        private static readonly Color AccentColor = new Color32(240, 205, 115, 255);
        private static readonly Color BodyColor = new Color32(245, 239, 222, 255);
        private static readonly Color MutedColor = new Color32(211, 196, 166, 255);
        private static readonly Color InsetColor = new Color(0f, 0f, 0f, 0.52f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        private static GameObject _panel;
        private static Text _coopNameText;
        private static Text _statusText;
        private static Text _pageLabel;
        private static Text _inboxPageLabel;
        private static Text _nestText;
        private static Text _flightText;
        private static Dropdown _recipientDropdown;
        private static Button _sendButton;
        private static Button _playerPrevButton;
        private static Button _playerNextButton;
        private static Button _inboxPrevButton;
        private static Button _inboxNextButton;
        private static RectTransform _playerGrid;
        private static RectTransform _outboxGrid;
        private static RectTransform _inboxGrid;
        private static int _playerPage;
        private static int _inboxPage;
        private static RavenCoop _coop;
        private static bool _open;
        private static bool _showingHistory;
        private static Button _historyToggleButton;
        private static Text _historyToggleLabel;
        private static GameObject _historyRoot;
        private static Text _historyBodyText;
        private static readonly List<GameObject> MailViewObjects = new List<GameObject>();
        private static ActiveFlightStatus _activeFlight;
        private static List<FlightHistoryEntry> _history = new List<FlightHistoryEntry>();
        private static List<RecipientInfo> _recipients = new List<RecipientInfo>();
        private static List<RecipientInfo> _recipientChoices = new List<RecipientInfo>();
        private static int _recipientIndex = -1;
        private static bool _restoreCursor;
        private static CursorLockMode _previousCursorLock;
        private static bool _previousCursorVisible;

        internal static bool IsOpen => _open;

        internal static void OnCustomGUIAvailable()
        {
            if (_open) Close();
            _panel = null;
            _coopNameText = null;
            _statusText = null;
            _pageLabel = null;
            _inboxPageLabel = null;
            _nestText = null;
            _flightText = null;
            _recipientDropdown = null;
            _sendButton = null;
            _playerPrevButton = null;
            _playerNextButton = null;
            _inboxPrevButton = null;
            _inboxNextButton = null;
            _playerGrid = null;
            _outboxGrid = null;
            _inboxGrid = null;
            _coop = null;
            _showingHistory = false;
            _historyToggleButton = null;
            _historyToggleLabel = null;
            _historyRoot = null;
            _historyBodyText = null;
            MailViewObjects.Clear();
            _activeFlight = null;
            _history.Clear();

            GUIManager gui = GUIManager.Instance;
            if (gui == null || GUIManager.CustomGUIFront == null) return;

            Build(gui);
        }

        internal static void Open(RavenCoop coop)
        {
            if (_panel == null)
            {
                Plugin.Error("Raven Coop panel is not built yet; the coop cannot open.");
                return;
            }

            _coop = coop;
            _playerPage = 0;
            _inboxPage = 0;
            _showingHistory = false;
            _activeFlight = null;
            _recipientChoices.Clear();
            _recipientIndex = -1;
            ApplyRightViewMode();
            Show();
            Refresh("Select an item to move one unit to the outbox.");
            RavenNetwork.RequestRecipients();
            ZNetView view = coop != null ? coop.GetComponent<ZNetView>() : null;
            if (view != null && view.IsValid()) RavenNetwork.RequestCoopStatus(view.GetZDO().m_uid);
        }

        internal static void Close()
        {
            if (_panel != null) _panel.SetActive(false);
            _open = false;
            _coop = null;
            GUIManager.BlockInput(false);
            if (_restoreCursor)
            {
                Cursor.lockState = _previousCursorLock;
                Cursor.visible = _previousCursorVisible;
                _restoreCursor = false;
            }
        }

        private static void Build(GUIManager gui)
        {
            _panel = gui.CreateWoodpanel(
                GUIManager.CustomGUIFront.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                PanelWidth,
                PanelHeight,
                false);
            _panel.name = "RavenCouriersCoopPanel";
            _panel.SetActive(false);
            _panel.AddComponent<CoopPanelRuntime>();

            CreateText(gui, "CoopTitle", "Raven Coop", _panel.transform,
                new Vector2(LeftX, -24f), new Vector2(680f, 40f), 32, AccentColor, TextAnchor.UpperLeft, true);
            _coopNameText = CreateText(gui, "CoopName", "", _panel.transform,
                new Vector2(LeftX, -68f), new Vector2(680f, 28f), 19, BodyColor, TextAnchor.UpperLeft, false);

            GameObject historyToggle = CreateButton(gui, "CoopHistoryToggle", "History",
                new Vector2(686f, -28f), new Vector2(118f, 44f));
            _historyToggleButton = historyToggle.GetComponent<Button>();
            _historyToggleLabel = historyToggle.GetComponentInChildren<Text>();
            _historyToggleButton.onClick.AddListener(ToggleHistoryView);

            GameObject closeButton = CreateButton(gui, "CoopClose", "Close",
                new Vector2(816f, -28f), new Vector2(112f, 44f));
            closeButton.GetComponent<Button>().onClick.AddListener(Close);

            CreateDivider(new Vector2(LeftX, -106f), new Vector2(PanelWidth - 64f, 1f));

            CreateSectionHeader(gui, "Your items", "Click a stack to move one unit to the outbox.",
                LeftX, -124f, GridWidth);
            _playerGrid = CreateGridRoot("CoopPlayerGrid", new Vector2(LeftX, -184f));
            _playerPrevButton = CreatePagingButton(gui, "CoopPrev", "Previous", new Vector2(LeftX, -668f), 112f,
                () => ChangePlayerPage(-1));
            _pageLabel = CreateText(gui, "CoopPageLabel", "", _panel.transform,
                new Vector2(152f, -668f), new Vector2(132f, 44f), 16, BodyColor, TextAnchor.MiddleCenter, false);
            _playerNextButton = CreatePagingButton(gui, "CoopNext", "Next", new Vector2(292f, -668f), 112f,
                () => ChangePlayerPage(1));

            CreateSectionHeader(gui, "Outbox", "The first item is sent. Click an item to return it.",
                RightX, -124f, 488f, MailViewObjects);
            _outboxGrid = CreateGridRoot("CoopOutboxGrid", new Vector2(RightX, -184f));
            MailViewObjects.Add(_outboxGrid.gameObject);

            CreateRecipientControls(gui);
            CreateNestAndFlight(gui);

            CreateSectionHeader(gui, "Inbox", "Click a delivered item to take it.",
                RightX, -536f, 488f, MailViewObjects);
            _inboxGrid = CreateGridRoot("CoopInboxGrid", new Vector2(RightX, -596f));
            MailViewObjects.Add(_inboxGrid.gameObject);
            _inboxPrevButton = CreatePagingButton(gui, "CoopInboxPrev", "Previous", new Vector2(RightX, -788f), 112f,
                () => ChangeInboxPage(-1));
            MailViewObjects.Add(_inboxPrevButton.gameObject);
            _inboxPageLabel = CreateText(gui, "CoopInboxPageLabel", "", _panel.transform,
                new Vector2(560f, -788f), new Vector2(248f, 44f), 16, BodyColor, TextAnchor.MiddleCenter, false);
            MailViewObjects.Add(_inboxPageLabel.gameObject);
            _inboxNextButton = CreatePagingButton(gui, "CoopInboxNext", "Next", new Vector2(816f, -788f), 112f,
                () => ChangeInboxPage(1));
            MailViewObjects.Add(_inboxNextButton.gameObject);

            BuildHistoryView(gui);

            _statusText = CreateText(gui, "CoopStatus", "", _panel.transform,
                new Vector2(LeftX, -852f), new Vector2(PanelWidth - 64f, 28f), 16, BodyColor,
                TextAnchor.UpperLeft, false);
        }

        private static void CreateRecipientControls(GUIManager gui)
        {
            Text label = CreateText(gui, "RecipientLabel", "Recipient", _panel.transform,
                new Vector2(RightX, -372f), new Vector2(320f, 20f), 16, AccentColor, TextAnchor.UpperLeft, false);
            MailViewObjects.Add(label.gameObject);

            GameObject dropdown = gui.CreateDropDown(_panel.transform, TopLeft, TopLeft,
                new Vector2(RightX, -396f), 16, 320f, 44f);
            dropdown.name = "CoopRecipientDropdown";
            _recipientDropdown = dropdown.GetComponent<Dropdown>();
            Place(dropdown.GetComponent<RectTransform>(), TopLeft, TopLeft,
                new Vector2(RightX, -396f), new Vector2(320f, 44f));
            _recipientDropdown.onValueChanged.AddListener(OnRecipientChanged);
            MailViewObjects.Add(dropdown);

            GameObject send = CreateButton(gui, "CoopSend", "Send one", new Vector2(RightX + 332f, -396f),
                new Vector2(156f, 44f));
            _sendButton = send.GetComponent<Button>();
            _sendButton.onClick.AddListener(SendSelected);
            MailViewObjects.Add(send);
        }

        private static void Show()
        {
            if (_panel == null) return;

            _previousCursorLock = Cursor.lockState;
            _previousCursorVisible = Cursor.visible;
            _restoreCursor = true;
            _open = true;
            _panel.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GUIManager.BlockInput(true);
        }

        internal static void Refresh(string message)
        {
            if (_coop == null) return;

            Container container = _coop.GetComponent<Container>();
            Player player = Player.m_localPlayer;
            if (container == null || player == null)
            {
                SetText(_statusText, "This coop has no storage, or you are not in the world.");
                return;
            }

            Inventory coopInventory = container.GetInventory();
            int inboxSlots = Plugin.InboxSlots.Value;
            string coopName = _coop.CoopName.Length > 0 ? _coop.CoopName : "Unnamed coop";
            SetText(_coopNameText, coopName);

            ClearChildren(_playerGrid);
            var playerItems = new List<ItemDrop.ItemData>(player.GetInventory().GetAllItems());
            int playerPages = PageCount(playerItems.Count, PlayerTilesPerPage);
            _playerPage = Mathf.Clamp(_playerPage, 0, playerPages - 1);
            int playerStart = _playerPage * PlayerTilesPerPage;
            int playerShown = Math.Min(PlayerTilesPerPage, playerItems.Count - playerStart);
            for (int i = 0; i < playerShown; i++)
            {
                ItemDrop.ItemData item = playerItems[playerStart + i];
                AddTile(_playerGrid, i, item, () => SendToOutbox(item), true);
            }
            if (playerItems.Count == 0)
            {
                AddEmptyMessage(_playerGrid, "Your inventory is empty.", GridWidth);
            }
            SetText(_pageLabel, $"Page {_playerPage + 1} of {playerPages}");
            if (_playerPrevButton != null) _playerPrevButton.interactable = _playerPage > 0;
            if (_playerNextButton != null) _playerNextButton.interactable = _playerPage < playerPages - 1;

            ClearChildren(_outboxGrid);
            List<ItemDrop.ItemData> outbox = ItemsIn(coopInventory, CoopLayout.Outbox);
            for (int i = 0; i < outbox.Count; i++)
            {
                ItemDrop.ItemData captured = outbox[i];
                AddTile(_outboxGrid, i, captured, () => ReturnFromOutbox(captured), true);
            }
            if (outbox.Count == 0)
            {
                AddEmptyMessage(_outboxGrid, "Outbox empty. Select an item on the left.", GridWidth);
            }

            ClearChildren(_inboxGrid);
            List<ItemDrop.ItemData> inbox = ItemsIn(coopInventory, CoopLayout.Inbox(inboxSlots));
            int inboxPages = PageCount(inbox.Count, InboxTilesPerPage);
            _inboxPage = Mathf.Clamp(_inboxPage, 0, inboxPages - 1);
            int inboxStart = _inboxPage * InboxTilesPerPage;
            int inboxShown = Math.Min(InboxTilesPerPage, inbox.Count - inboxStart);
            for (int i = 0; i < inboxShown; i++)
            {
                ItemDrop.ItemData captured = inbox[inboxStart + i];
                AddTile(_inboxGrid, i, captured, () => TakeFromInbox(captured), true);
            }
            if (inbox.Count == 0)
            {
                AddEmptyMessage(_inboxGrid, "Inbox empty. Delivered letters will appear here.", GridWidth);
            }
            SetText(_inboxPageLabel, $"Page {_inboxPage + 1} of {inboxPages}");
            if (_inboxPrevButton != null) _inboxPrevButton.interactable = _inboxPage > 0;
            if (_inboxNextButton != null) _inboxNextButton.interactable = _inboxPage < inboxPages - 1;

            RefreshNest(coopInventory);
            RefreshFlight(ItemsIn(coopInventory, CoopLayout.Flight(inboxSlots)));
            SyncUnreadCountZdo(inbox.Count);
            SetText(_statusText, message);
            UpdateSendButtonState();
        }

        private static void SyncUnreadCountZdo(int inboxCount)
        {
            if (_coop == null || _coop.UnreadCount == inboxCount) return;
            ZNetView view = _coop.GetComponent<ZNetView>();
            if (view == null || !view.IsValid()) return;
            view.ClaimOwnership();
            view.GetZDO().Set(RavenCoop.UnreadCountKey, inboxCount);
        }

        private static void RefreshNest(Inventory inventory)
        {
            bool home = _coop != null && _coop.IsRavenHome;
            SetText(_nestText, home ? "Raven\nHome on the coop" : "Raven\nAway delivering mail");
        }

        private static void RefreshFlight(List<ItemDrop.ItemData> flight)
        {
            if (_activeFlight != null && _activeFlight.HasFlight)
            {
                TickCountdown();
                return;
            }

            if (flight.Count == 0)
            {
                SetText(_flightText, "In flight\nNothing in flight");
                return;
            }

            string label = flight.Count == 1 ? ItemName(flight[0]) : $"{ItemName(flight[0])} +{flight.Count - 1} more";
            SetText(_flightText, "In flight\n" + label);
        }

        internal static void TickCountdown()
        {
            if (!_open || _flightText == null) return;
            if (_activeFlight == null || !_activeFlight.HasFlight || ZNet.instance == null)
            {
                if (_coop != null && _coop.IsRavenHome)
                {
                    SetText(_flightText, "In flight\nNothing in flight");
                }
                return;
            }

            double now = ZNet.instance.GetTimeSeconds();
            double arrivalAt = _activeFlight.DepartedAt + _activeFlight.OutboundDuration;
            double returnAt = arrivalAt + _activeFlight.ReturnDuration;
            string target = string.IsNullOrWhiteSpace(_activeFlight.RecipientName)
                ? "recipient"
                : _activeFlight.RecipientName;

            if (_activeFlight.Status == FlightStatus.Outbound && now < arrivalAt)
            {
                int sec = Math.Max(1, (int)Math.Ceiling(arrivalAt - now));
                SetText(_flightText, $"In flight\nTo {target}: arriving in {sec}s");
            }
            else if (now < returnAt)
            {
                int sec = Math.Max(1, (int)Math.Ceiling(returnAt - now));
                SetText(_flightText, $"In flight\nReturning home: {sec}s");
            }
            else if (_coop != null && _coop.IsRavenHome)
            {
                _activeFlight = null;
                SetText(_flightText, "In flight\nNothing in flight");
                SetText(_nestText, "Raven\nHome on the coop");
                UpdateSendButtonState();
            }
            else
            {
                SetText(_flightText, "In flight\nLanding on the coop...");
                if (_coop != null)
                {
                    ZNetView view = _coop.GetComponent<ZNetView>();
                    if (view != null && view.IsValid()) RavenNetwork.RequestCoopStatus(view.GetZDO().m_uid);
                }
            }
        }

        private static void SendToOutbox(ItemDrop.ItemData item)
        {
            if (LetterItem.IsLetter(item) && !LetterItem.CanSend(item))
            {
                Refresh("Seal the letter before placing it in the outbox.");
                return;
            }
            if (BookItem.IsBook(item) && !BookItem.CanSend(item))
            {
                Refresh("Bind the book before placing it in the outbox.");
                return;
            }

            Container container = _coop != null ? _coop.GetComponent<Container>() : null;
            Player player = Player.m_localPlayer;
            if (container == null || player == null) return;

            Inventory coopInventory = container.GetInventory();
            Vector2i? slot = FindFreeOutboxSlot(coopInventory);
            if (slot == null)
            {
                Refresh("The outbox is full.");
                return;
            }

            Vector2i target = slot.Value;
            if (!coopInventory.MoveItemToThis(player.GetInventory(), item, 1, target.x, target.y))
            {
                Refresh("The coop would not accept one unit of that item.");
                return;
            }

            Refresh($"Moved one {ItemShortLabel(item)} to the outbox.");
        }

        private static void TakeFromInbox(ItemDrop.ItemData item)
        {
            Container container = _coop != null ? _coop.GetComponent<Container>() : null;
            Player player = Player.m_localPlayer;
            if (container == null || player == null) return;
            if (_coop == null || !_coop.IsOwner(player.GetPlayerID()))
            {
                Refresh("Only the character who owns this coop can take its mail.");
                return;
            }

            Inventory coopInventory = container.GetInventory();
            Vector2i original = new Vector2i(item.m_gridPos.x, item.m_gridPos.y);
            if (!coopInventory.RemoveItem(item))
            {
                Refresh("Could not take that item out of the inbox.");
                return;
            }

            if (!player.GetInventory().AddItem(item))
            {
                coopInventory.AddItem(item, original);
                Refresh("Your inventory is full. The item stays in the inbox.");
                return;
            }

            Refresh($"Took {ItemShortLabel(item)} from the inbox.");
        }

        private static void ReturnFromOutbox(ItemDrop.ItemData item)
        {
            Container container = _coop != null ? _coop.GetComponent<Container>() : null;
            Player player = Player.m_localPlayer;
            if (container == null || player == null) return;

            Inventory coopInventory = container.GetInventory();
            Vector2i original = new Vector2i(item.m_gridPos.x, item.m_gridPos.y);
            if (!coopInventory.RemoveItem(item))
            {
                Refresh("Could not take that item out of the outbox.");
                return;
            }

            if (!player.GetInventory().AddItem(item))
            {
                coopInventory.AddItem(item, original);
                Refresh("Your inventory is full. The item stays in the outbox.");
                return;
            }

            Refresh($"Returned {ItemShortLabel(item)} to your inventory.");
        }

        internal static void OnRecipientsReceived(List<RecipientInfo> recipients)
        {
            _recipients = new List<RecipientInfo>(recipients);
            if (!_open) return;
            RebuildRecipientDropdown();
            UpdateSendButtonState();
        }

        internal static void OnSendResult(bool success, string message)
        {
            if (!_open) return;
            Refresh(message);
            if (success)
            {
                CoopPanelRuntime.RefreshSoon(0.6f, message);
                RavenNetwork.RequestRecipients();
                ZNetView view = _coop != null ? _coop.GetComponent<ZNetView>() : null;
                if (view != null && view.IsValid()) RavenNetwork.RequestCoopStatus(view.GetZDO().m_uid);
            }
        }

        internal static void OnCoopStatusReceived(ActiveFlightStatus status, List<FlightHistoryEntry> history)
        {
            _activeFlight = status;
            _history = history ?? new List<FlightHistoryEntry>();
            if (!_open) return;

            TickCountdown();
            RefreshHistoryText();
        }

        private static void ToggleHistoryView()
        {
            _showingHistory = !_showingHistory;
            ApplyRightViewMode();
            if (_showingHistory)
            {
                ZNetView view = _coop != null ? _coop.GetComponent<ZNetView>() : null;
                if (view != null && view.IsValid()) RavenNetwork.RequestCoopStatus(view.GetZDO().m_uid);
            }
        }

        private static void ApplyRightViewMode()
        {
            foreach (GameObject go in MailViewObjects)
            {
                if (go != null) go.SetActive(!_showingHistory);
            }
            if (_historyRoot != null) _historyRoot.SetActive(_showingHistory);
            if (_historyToggleLabel != null) _historyToggleLabel.text = _showingHistory ? "Mail" : "History";
            if (_showingHistory) RefreshHistoryText();
        }

        private static void BuildHistoryView(GUIManager gui)
        {
            _historyRoot = CreateInset("CoopHistoryRoot", new Vector2(RightX, -124f), new Vector2(488f, 708f));
            CreateText(gui, "HistoryHeader", "Delivery History", _historyRoot.transform,
                new Vector2(16f, -14f), new Vector2(456f, 28f), 22, AccentColor, TextAnchor.UpperLeft, false);
            CreateText(gui, "HistoryHint", "Recent mail sent or received by this character.", _historyRoot.transform,
                new Vector2(16f, -44f), new Vector2(456f, 22f), 15, MutedColor, TextAnchor.UpperLeft, false);

            _historyBodyText = CreateText(gui, "HistoryBody", "", _historyRoot.transform,
                new Vector2(16f, -78f), new Vector2(456f, 614f), 15, BodyColor, TextAnchor.UpperLeft, false);
            _historyRoot.SetActive(false);
        }

        private static void RefreshHistoryText()
        {
            if (_historyBodyText == null) return;
            if (_history == null || _history.Count == 0)
            {
                _historyBodyText.text = "No deliveries recorded yet.";
                return;
            }

            long localId = Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;
            var lines = new List<string>(_history.Count);
            for (int i = 0; i < _history.Count; i++)
            {
                FlightHistoryEntry entry = _history[i];
                bool isSender = entry.SenderId == localId;
                string direction = isSender ? "Sent" : "Received";
                string arrow = isSender ? "->" : "<-";
                string other = isSender ? entry.RecipientName : entry.SenderName;
                if (string.IsNullOrWhiteSpace(other)) other = "Unknown";

                string detail = entry.Status;
                if (!string.IsNullOrWhiteSpace(entry.Reason)) detail += ": " + entry.Reason;
                lines.Add($"[{direction}] {entry.ItemName} {arrow} {other} ({detail})");
            }
            _historyBodyText.text = string.Join("\n", lines);
        }

        private static void RebuildRecipientDropdown()
        {
            if (_recipientDropdown == null) return;

            long selectedId = SelectedRecipient()?.PlayerId ?? 0L;
            long localId = Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;
            _recipientChoices = _recipients.FindAll(r => r.PlayerId != localId && r.Mode != RecipientDeliveryMode.Self);
            _recipientChoices.Sort((a, b) =>
            {
                int online = b.Online.CompareTo(a.Online);
                return online != 0 ? online : string.Compare(a.CharacterName, b.CharacterName, StringComparison.OrdinalIgnoreCase);
            });

            _recipientDropdown.onValueChanged.RemoveListener(OnRecipientChanged);
            _recipientDropdown.ClearOptions();
            var labels = new List<string>();
            int selectedIndex = -1;
            for (int i = 0; i < _recipientChoices.Count; i++)
            {
                RecipientInfo recipient = _recipientChoices[i];
                labels.Add(RecipientLabel(recipient));
                if (recipient.PlayerId == selectedId) selectedIndex = i;
            }

            if (labels.Count == 0)
            {
                labels.Add("No other characters known");
                _recipientIndex = -1;
            }
            else
            {
                _recipientIndex = selectedIndex >= 0 ? selectedIndex : 0;
            }

            _recipientDropdown.AddOptions(labels);
            _recipientDropdown.SetValueWithoutNotify(_recipientIndex < 0 ? 0 : _recipientIndex);
            _recipientDropdown.RefreshShownValue();
            _recipientDropdown.onValueChanged.AddListener(OnRecipientChanged);
        }

        private static string RecipientLabel(RecipientInfo recipient)
        {
            string mode;
            switch (recipient.Mode)
            {
                case RecipientDeliveryMode.Box: mode = "online, box"; break;
                case RecipientDeliveryMode.Direct: mode = "online, direct"; break;
                case RecipientDeliveryMode.OfflineBox: mode = "offline, box"; break;
                case RecipientDeliveryMode.OfflineNoBox: mode = "offline, no box"; break;
                default: mode = "unavailable"; break;
            }
            if (recipient.CooldownSeconds > 0d) mode += $", {Math.Ceiling(recipient.CooldownSeconds)}s cooldown";
            return recipient.CharacterName + "  -  " + mode;
        }

        private static void OnRecipientChanged(int index)
        {
            _recipientIndex = index;
            UpdateSendButtonState();

            RecipientInfo recipient = SelectedRecipient();
            if (recipient == null) return;
            if (recipient.Mode == RecipientDeliveryMode.OfflineNoBox)
            {
                SetText(_statusText, recipient.CharacterName + " is offline and has no raven box.");
            }
            else if (recipient.CooldownSeconds > 0d)
            {
                SetText(_statusText, $"That recipient is on cooldown for {Math.Ceiling(recipient.CooldownSeconds)} more seconds.");
            }
            else
            {
                SetText(_statusText, "Ready to send one item to " + recipient.CharacterName + ".");
            }
        }

        private static RecipientInfo SelectedRecipient() =>
            _recipientIndex >= 0 && _recipientIndex < _recipientChoices.Count ? _recipientChoices[_recipientIndex] : null;

        private static ItemDrop.ItemData FirstOutboxItem()
        {
            if (_coop == null) return null;
            Container container = _coop.GetComponent<Container>();
            if (container == null || container.GetInventory() == null) return null;
            return FirstItemIn(container.GetInventory(), CoopLayout.Outbox);
        }

        private static void SendSelected()
        {
            RecipientInfo recipient = SelectedRecipient();
            ItemDrop.ItemData item = FirstOutboxItem();
            ZNetView view = _coop != null ? _coop.GetComponent<ZNetView>() : null;
            if (recipient == null || item == null || view == null || !view.IsValid()) return;
            if (recipient.Mode == RecipientDeliveryMode.OfflineNoBox || recipient.CooldownSeconds > 0d) return;

            _sendButton.interactable = false;
            SetText(_statusText, "Sending one item to " + recipient.CharacterName + "...");
            RavenNetwork.RequestSend(view.GetZDO().m_uid, recipient.PlayerId, item.m_gridPos.x, item.m_gridPos.y);
        }

        private static void UpdateSendButtonState()
        {
            if (_sendButton == null) return;
            RecipientInfo recipient = SelectedRecipient();
            ItemDrop.ItemData first = FirstOutboxItem();
            bool itemReady = first != null
                && (!LetterItem.IsLetter(first) || LetterItem.CanSend(first))
                && (!BookItem.IsBook(first) || BookItem.CanSend(first));
            bool enabled = _coop != null && _coop.IsRavenHome && itemReady && recipient != null
                && recipient.Mode != RecipientDeliveryMode.OfflineNoBox
                && recipient.Mode != RecipientDeliveryMode.Self
                && recipient.CooldownSeconds <= 0d;
            _sendButton.interactable = enabled;
        }

        private static void ChangePlayerPage(int delta)
        {
            _playerPage = Math.Max(0, _playerPage + delta);
            Refresh("Select an item to move one unit to the outbox.");
        }

        private static void ChangeInboxPage(int delta)
        {
            _inboxPage = Math.Max(0, _inboxPage + delta);
            Refresh("Delivered items wait here.");
        }

        private static Vector2i? FindFreeOutboxSlot(Inventory inventory)
        {
            for (int i = CoopLayout.Outbox.Start; i < CoopLayout.Outbox.End; i++)
            {
                Vector2i slot = SlotPosition(i);
                if (inventory.GetItemAt(slot.x, slot.y) == null) return slot;
            }
            return null;
        }

        private static List<ItemDrop.ItemData> ItemsIn(Inventory inventory, SlotRange range)
        {
            var items = new List<ItemDrop.ItemData>();
            for (int i = range.Start; i < range.End; i++)
            {
                ItemDrop.ItemData item = ItemAt(inventory, i);
                if (item != null) items.Add(item);
            }
            return items;
        }

        private static ItemDrop.ItemData FirstItemIn(Inventory inventory, SlotRange range)
        {
            for (int i = range.Start; i < range.End; i++)
            {
                ItemDrop.ItemData item = ItemAt(inventory, i);
                if (item != null) return item;
            }
            return null;
        }

        private static ItemDrop.ItemData ItemAt(Inventory inventory, int index)
        {
            Vector2i slot = SlotPosition(index);
            return inventory.GetItemAt(slot.x, slot.y);
        }

        private static Vector2i SlotPosition(int index) =>
            new Vector2i(index % CoopLayout.ColumnCount, index / CoopLayout.ColumnCount);

        private static int PageCount(int itemCount, int perPage) =>
            Math.Max(1, (itemCount + perPage - 1) / perPage);

        private static string ItemName(ItemDrop.ItemData item) => Localization.instance.Localize(item.m_shared.m_name);

        private static string FirstLineSnippet(string text, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string normalized = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            while (normalized.Contains("  ")) normalized = normalized.Replace("  ", " ");
            if (normalized.Length <= maxChars) return normalized;
            return normalized.Substring(0, maxChars - 3).TrimEnd() + "...";
        }

        private static string ItemTileLabel(ItemDrop.ItemData item)
        {
            if (BookItem.IsBook(item))
            {
                string title = FirstLineSnippet(BookItem.GetTitle(item), 12);
                if (!string.IsNullOrEmpty(title)) return title;
                return BookItem.IsBound(item) ? "Book" : "Draft";
            }

            if (!LetterItem.IsLetter(item)) return ItemName(item);

            string snippet = FirstLineSnippet(LetterItem.GetText(item), 12);
            if (!string.IsNullOrEmpty(snippet)) return snippet;
            return LetterItem.IsSealed(item) ? "Letter" : "Draft";
        }

        private static string ItemShortLabel(ItemDrop.ItemData item)
        {
            if (BookItem.IsBook(item))
            {
                string title = FirstLineSnippet(BookItem.GetTitle(item), 24);
                return string.IsNullOrEmpty(title) ? ItemName(item) : $"\"{title}\"";
            }

            if (!LetterItem.IsLetter(item)) return ItemName(item);

            string snippet = FirstLineSnippet(LetterItem.GetText(item), 24);
            return string.IsNullOrEmpty(snippet) ? ItemName(item) : $"\"{snippet}\"";
        }

        internal static void ShowTileHover(ItemDrop.ItemData item)
        {
            if (!_open || item == null) return;
            if (BookItem.IsBook(item))
            {
                BookDocument doc = BookItem.ReadDocument(item);
                string title = FirstLineSnippet(doc.Title, 40);
                if (string.IsNullOrEmpty(title)) title = BookDocument.DefaultTitle;
                string pagePart = doc.PageCount == 1 ? "1 page" : $"{doc.PageCount} pages";
                if (!doc.IsBound)
                {
                    SetText(_statusText, $"Draft book \"{title}\" ({pagePart}, bind before sending)");
                    return;
                }

                string author = string.IsNullOrWhiteSpace(doc.Author) ? "" : $", by {doc.Author}";
                SetText(_statusText, $"Book \"{title}\" ({pagePart}{author}) - right-click to read");
                return;
            }

            if (!LetterItem.IsLetter(item))
            {
                string count = item.m_stack > 1 ? $" (x{item.m_stack})" : "";
                SetText(_statusText, ItemName(item) + count);
                return;
            }

            string snippet = FirstLineSnippet(LetterItem.GetText(item), 56);
            string body = string.IsNullOrEmpty(snippet) ? "(blank)" : $"\"{snippet}\"";
            if (!LetterItem.IsSealed(item))
            {
                SetText(_statusText, $"Draft letter - {body} (seal before sending)");
                return;
            }

            WaxSealColor color = WaxSealCatalog.GetColor(LetterItem.GetSealColorId(item));
            WaxSealEmblem emblem = WaxSealCatalog.GetEmblem(LetterItem.GetSealEmblemId(item));
            string signer = LetterItem.GetSigner(item);
            string signedPart = string.IsNullOrEmpty(signer) ? "" : $", by {signer}";
            SetText(_statusText, $"Letter [{color.DisplayName} / {emblem.DisplayName}{signedPart}] - {body}");
        }

        private static void AddTile(RectTransform grid, int index, ItemDrop.ItemData item,
            UnityAction onClick, bool interactive)
        {
            int column = index % Columns;
            int row = index / Columns;
            Vector2 position = new Vector2(column * (TileSize + TileGap), -row * (TileSize + TileGap));

            GameObject tile;
            if (interactive)
            {
                tile = GUIManager.Instance.CreateButton("", grid, TopLeft, TopLeft, Vector2.zero, TileSize, TileSize);
                Button button = tile.GetComponent<Button>();
                button.onClick.AddListener(onClick);
                button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            }
            else
            {
                tile = new GameObject("CoopItem", typeof(RectTransform), typeof(Image));
                tile.transform.SetParent(grid, false);
                tile.GetComponent<Image>().color = InsetColor;
            }

            tile.name = "CoopTile_" + index;
            tile.transform.SetParent(grid, false);
            Place(tile.GetComponent<RectTransform>(), TopLeft, TopLeft, position, new Vector2(TileSize, TileSize));
            CoopTileHover hover = tile.AddComponent<CoopTileHover>();
            hover.Item = item;

            var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(tile.transform, false);
            Image icon = iconObject.GetComponent<Image>();
            icon.sprite = item.m_shared.m_icons != null && item.m_shared.m_icons.Length > 0 ? item.m_shared.m_icons[0] : null;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Place(iconObject.GetComponent<RectTransform>(), TopLeft, TopLeft,
                new Vector2(12f, -7f), new Vector2(60f, 46f));

            CreateText(GUIManager.Instance, "ItemName", ItemTileLabel(item), tile.transform,
                new Vector2(4f, -56f), new Vector2(76f, 25f), 13, BodyColor, TextAnchor.UpperCenter, false);
            if (item.m_stack > 1)
            {
                CreateText(GUIManager.Instance, "ItemStack", "x" + item.m_stack, tile.transform,
                    new Vector2(48f, -7f), new Vector2(32f, 20f), 14, AccentColor, TextAnchor.UpperRight, false);
            }
        }

        private static void AddEmptyMessage(RectTransform grid, string message, float width)
        {
            CreateText(GUIManager.Instance, "Empty", message, grid,
                new Vector2(8f, -8f), new Vector2(width - 16f, 54f), 16, MutedColor, TextAnchor.UpperLeft, false);
        }

        private static RectTransform CreateGridRoot(string name, Vector2 position)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(_panel.transform, false);
            RectTransform rect = root.GetComponent<RectTransform>();
            Place(rect, TopLeft, TopLeft, position, new Vector2(GridWidth, 0f));
            return rect;
        }

        private static void CreateNestAndFlight(GUIManager gui)
        {
            GameObject nestBox = CreateInset("CoopNest", new Vector2(RightX, -456f), new Vector2(236f, 64f));
            _nestText = CreateText(gui, "NestText", "", nestBox.transform,
                new Vector2(12f, -9f), new Vector2(212f, 48f), 16, BodyColor, TextAnchor.UpperLeft, false);
            MailViewObjects.Add(nestBox);

            GameObject flightBox = CreateInset("CoopFlight", new Vector2(672f, -456f), new Vector2(256f, 64f));
            _flightText = CreateText(gui, "FlightText", "", flightBox.transform,
                new Vector2(12f, -9f), new Vector2(232f, 48f), 16, BodyColor, TextAnchor.UpperLeft, false);
            MailViewObjects.Add(flightBox);
        }

        private static GameObject CreateInset(string name, Vector2 position, Vector2 size)
        {
            var inset = new GameObject(name, typeof(RectTransform), typeof(Image));
            inset.transform.SetParent(_panel.transform, false);
            inset.GetComponent<Image>().color = InsetColor;
            Place(inset.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);
            return inset;
        }

        private static void CreateSectionHeader(GUIManager gui, string title, string helper,
            float x, float y, float width, List<GameObject> track = null)
        {
            Text header = CreateText(gui, title + "Header", title, _panel.transform,
                new Vector2(x, y), new Vector2(width, 28f), 22, AccentColor, TextAnchor.UpperLeft, false);
            Text hint = CreateText(gui, title + "Hint", helper, _panel.transform,
                new Vector2(x, y - 30f), new Vector2(width, 22f), 15, MutedColor, TextAnchor.UpperLeft, false);
            if (track != null)
            {
                track.Add(header.gameObject);
                track.Add(hint.gameObject);
            }
        }

        private static void CreateDivider(Vector2 position, Vector2 size)
        {
            var divider = new GameObject("CoopDivider", typeof(RectTransform), typeof(Image));
            divider.transform.SetParent(_panel.transform, false);
            divider.GetComponent<Image>().color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.35f);
            Place(divider.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);
        }

        private static GameObject CreateButton(GUIManager gui, string name, string label,
            Vector2 position, Vector2 size)
        {
            GameObject button = gui.CreateButton(label, _panel.transform, TopLeft, TopLeft,
                Vector2.zero, size.x, size.y);
            button.name = name;
            button.transform.SetParent(_panel.transform, false);
            Place(button.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);
            Button component = button.GetComponent<Button>();
            gui.ApplyButtonStyle(component, 16);
            component.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            return button;
        }

        private static Button CreatePagingButton(GUIManager gui, string name, string label,
            Vector2 position, float width, UnityAction onClick)
        {
            GameObject button = CreateButton(gui, name, label, position, new Vector2(width, 44f));
            Button component = button.GetComponent<Button>();
            component.onClick.AddListener(onClick);
            return component;
        }

        private static void ClearChildren(RectTransform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void SetText(Text target, string value)
        {
            if (target != null) target.text = value;
        }

        private static Text CreateText(GUIManager gui, string name, string value, Transform parent,
            Vector2 position, Vector2 size, int fontSize, Color color, TextAnchor alignment, bool title)
        {
            GameObject textObject = gui.CreateText(
                value,
                parent,
                TopLeft,
                TopLeft,
                position,
                title ? gui.NorseBold : gui.AveriaSerif,
                fontSize,
                color,
                false,
                Color.clear,
                size.x,
                size.y,
                false);
            textObject.name = name;
            textObject.transform.SetParent(parent, false);

            var text = textObject.GetComponent<Text>();
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            Place(text.rectTransform, TopLeft, TopLeft, position, size);
            return text;
        }
    }

    internal sealed class CoopTileHover : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        internal ItemDrop.ItemData Item;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Item != null) CoopPanel.ShowTileHover(Item);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Item == null || eventData == null || eventData.button != PointerEventData.InputButton.Right) return;
            if (BookItem.IsBook(Item))
            {
                BookEditor.Open(Item, null);
            }
            else if (LetterItem.IsLetter(Item))
            {
                LetterEditor.Open(Item, null);
            }
        }
    }

    // Closes the coop panel on Escape while it is open.
    internal sealed class CoopPanelRuntime : MonoBehaviour
    {
        private static CoopPanelRuntime _instance;
        private float _nextRecipients;
        private float _nextCountdown;

        private void Awake() => _instance = this;

        internal static void RefreshSoon(float delay, string message)
        {
            if (_instance != null) _instance.StartCoroutine(_instance.RefreshAfter(delay, message));
        }

        private System.Collections.IEnumerator RefreshAfter(float delay, string message)
        {
            yield return new WaitForSeconds(delay);
            if (CoopPanel.IsOpen) CoopPanel.Refresh(message);
        }

        private void Update()
        {
            if (!CoopPanel.IsOpen) return;
            if (BookEditor.IsOpen || LetterEditor.IsOpen) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CoopPanel.Close();
                return;
            }

            if (Time.time >= _nextCountdown)
            {
                _nextCountdown = Time.time + 1f;
                CoopPanel.TickCountdown();
            }

            if (Time.time >= _nextRecipients)
            {
                _nextRecipients = Time.time + 5f;
                RavenNetwork.RequestRecipients();
            }
        }
    }
}