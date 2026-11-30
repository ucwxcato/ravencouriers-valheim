using System;
using System.Collections.Generic;
using System.Text;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RavenCouriers.Coop
{
    // The coop's custom inventory panel. Built like RuneStorage's terminal panel: a Jötunn wood panel under
    // GUIManager.CustomGUIFront, rebuilt on OnCustomGUIAvailable, and shown or hidden on demand.
    //
    // Layout (top-left origin, 720x560). Items are icon tiles, four across, with no scroll list:
    //   left:  "Your items" tiles, 16 per page with Prev and Next. Click a tile to move its stack into the outbox.
    //   right: "Outbox" tiles. Click a tile to return it to you.
    //          Inbox and in-flight stay as read-only text for now.
    //
    // Moves are checked before anything is removed, so a full outbox or inventory cannot lose items.
    internal static class CoopPanel
    {
        private const float PanelWidth = 720f;
        private const float PanelHeight = 560f;
        private const float TileSize = 72f;
        private const float TileGap = 8f;
        private const int Columns = 4;
        private const int PlayerRows = 4;
        private const int PlayerTilesPerPage = Columns * PlayerRows;

        private static readonly Color AccentColor = new Color(0.95f, 0.82f, 0.45f);
        private static readonly Color BodyColor = new Color(0.96f, 0.94f, 0.89f);
        private static readonly Color InsetColor = new Color(0f, 0f, 0f, 0.42f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        private static GameObject _panel;
        private static Text _statusText;
        private static Text _pageLabel;
        private static Text _inboxText;
        private static Text _flightText;
        private static RectTransform _playerGrid;
        private static RectTransform _outboxGrid;
        private static int _playerPage;
        private static RavenCoop _coop;
        private static bool _open;
        private static bool _restoreCursor;
        private static CursorLockMode _previousCursorLock;
        private static bool _previousCursorVisible;

        internal static bool IsOpen => _open;

        internal static void OnCustomGUIAvailable()
        {
            if (_open) Close();
            _panel = null;
            _statusText = null;
            _pageLabel = null;
            _inboxText = null;
            _flightText = null;
            _playerGrid = null;
            _outboxGrid = null;
            _coop = null;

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
            Show();
            Refresh("Click an item to move it.");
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

            Text title = CreateText(gui, "CoopTitle", "Raven Coop", new Vector2(PanelWidth, 40f), 30, AccentColor,
                TextAnchor.UpperCenter, true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(PanelWidth, 40f));

            _statusText = CreateText(gui, "CoopStatus", "", new Vector2(652f, 28f), 17, BodyColor, TextAnchor.UpperLeft, false);
            Place(_statusText.rectTransform, TopLeft, TopLeft, new Vector2(34f, -74f), new Vector2(652f, 28f));

            // Left: your items, with paging.
            CreateHeader("CoopHeaderPlayer", "Your items (click to send)", new Vector2(34f, -112f), 320f);
            _playerGrid = CreateGridRoot("CoopPlayerGrid", new Vector2(34f, -140f));

            Vector2 pageRow = new Vector2(34f, -(140f + PlayerRows * TileSize + (PlayerRows - 1) * TileGap + 10f));
            CreatePagingButton(gui, "CoopPrev", "< Prev", pageRow, 90f, () => ChangePage(-1));
            _pageLabel = CreateText(gui, "CoopPageLabel", "", new Vector2(140f, 34f), 17, BodyColor, TextAnchor.MiddleCenter, false);
            Place(_pageLabel.rectTransform, TopLeft, TopLeft, pageRow + new Vector2(100f, 0f), new Vector2(140f, 34f));
            CreatePagingButton(gui, "CoopNext", "Next >", pageRow + new Vector2(250f, 0f), 90f, () => ChangePage(1));

            // Right: outbox tiles (two rows of four), then read-only inbox and in-flight.
            CreateHeader("CoopHeaderOutbox", "Outbox (click to return)", new Vector2(366f, -112f), 320f);
            _outboxGrid = CreateGridRoot("CoopOutboxGrid", new Vector2(366f, -140f));

            CreateHeader("CoopHeaderInbox", "Inbox (received)", new Vector2(366f, -316f), 320f);
            _inboxText = CreateInsetText(gui, "CoopInbox", new Vector2(366f, -344f), new Vector2(320f, 96f));

            CreateHeader("CoopHeaderFlight", "In flight", new Vector2(366f, -452f), 320f);
            _flightText = CreateInsetText(gui, "CoopFlight", new Vector2(366f, -480f), new Vector2(320f, 56f));

            GameObject closeButton = gui.CreateButton(
                "Close",
                _panel.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-74f, -38f),
                86f,
                36f);
            closeButton.transform.SetParent(_panel.transform, false);
            closeButton.GetComponent<Button>().onClick.AddListener(Close);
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

        // Rebuilds the tiles and read-only sections from the live inventories.
        private static void Refresh(string message)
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

            // Your items: one tile per stack, paged.
            ClearChildren(_playerGrid);
            var playerItems = new List<ItemDrop.ItemData>(player.GetInventory().GetAllItems());
            int pages = Math.Max(1, (playerItems.Count + PlayerTilesPerPage - 1) / PlayerTilesPerPage);
            _playerPage = Math.Max(0, Math.Min(_playerPage, pages - 1));
            int start = _playerPage * PlayerTilesPerPage;
            for (int i = 0; i < PlayerTilesPerPage && start + i < playerItems.Count; i++)
            {
                ItemDrop.ItemData item = playerItems[start + i];
                AddTile(_playerGrid, i, item, () => SendToOutbox(item));
            }
            SetText(_pageLabel, $"Page {_playerPage + 1} of {pages}");

            // Outbox: stacks in the outbox row of the coop's grid, shown as tiles.
            ClearChildren(_outboxGrid);
            int outboxTile = 0;
            var inbox = new StringBuilder();
            var flight = new StringBuilder();
            foreach (ItemDrop.ItemData item in coopInventory.GetAllItems())
            {
                int index = CoopLayout.IndexOf(item.m_gridPos.x, item.m_gridPos.y);
                if (CoopLayout.Outbox.Contains(index))
                {
                    ItemDrop.ItemData captured = item;
                    AddTile(_outboxGrid, outboxTile++, item, () => ReturnFromOutbox(captured));
                }
                else if (CoopLayout.Inbox(inboxSlots).Contains(index)) inbox.Append(ItemLabel(item)).Append('\n');
                else if (CoopLayout.Flight(inboxSlots).Contains(index)) flight.Append(ItemLabel(item)).Append('\n');
            }

            SetText(_inboxText, inbox.Length > 0 ? inbox.ToString() : "Empty");
            SetText(_flightText, flight.Length > 0 ? flight.ToString() : "Nothing in flight");

            string coopName = _coop.CoopName.Length > 0 ? _coop.CoopName : "Unnamed coop";
            SetText(_statusText, $"{coopName}. {message}");
        }

        // Moves a whole stack from your inventory into the first free outbox slot.
        private static void SendToOutbox(ItemDrop.ItemData item)
        {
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

            // Remove from the player only after the slot is confirmed, and put the stack back if the move fails.
            Vector2i target = slot.Value;
            if (!player.GetInventory().RemoveItem(item))
            {
                Refresh("Could not take that item from your inventory.");
                return;
            }

            if (!coopInventory.AddItem(item, target))
            {
                player.GetInventory().AddItem(item);
                Refresh("The coop would not accept that item. It is still in your inventory.");
                return;
            }

            Refresh($"Sent {ItemName(item)} to the outbox.");
        }

        // Moves a stack from the outbox back to your inventory, and restores its slot if you have no room.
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

            Refresh($"Returned {ItemName(item)} to your inventory.");
        }

        private static void ChangePage(int delta)
        {
            _playerPage = Math.Max(0, _playerPage + delta);
            Refresh("Click an item to move it.");
        }

        private static Vector2i? FindFreeOutboxSlot(Inventory inventory)
        {
            for (int i = CoopLayout.Outbox.Start; i < CoopLayout.Outbox.End; i++)
            {
                int x = i % CoopLayout.ColumnCount;
                int y = i / CoopLayout.ColumnCount;
                if (inventory.GetItemAt(x, y) == null) return new Vector2i(x, y);
            }
            return null;
        }

        private static string ItemName(ItemDrop.ItemData item) => Localization.instance.Localize(item.m_shared.m_name);

        private static string ItemLabel(ItemDrop.ItemData item) => $"{ItemName(item)}  x{item.m_stack}";

        // One clickable icon tile. Lays out by position in a fixed grid, four across.
        private static void AddTile(RectTransform grid, int index, ItemDrop.ItemData item, UnityAction onClick)
        {
            int column = index % Columns;
            int row = index / Columns;
            Vector2 position = new Vector2(column * (TileSize + TileGap), -row * (TileSize + TileGap));

            GameObject tile = GUIManager.Instance.CreateButton("", grid, TopLeft, TopLeft, Vector2.zero, TileSize, TileSize);
            tile.name = "CoopTile_" + index;
            tile.transform.SetParent(grid, false);
            Place(tile.GetComponent<RectTransform>(), TopLeft, TopLeft, position, new Vector2(TileSize, TileSize));
            tile.GetComponent<Button>().onClick.AddListener(onClick);

            // The item icon fills the tile, inset a little so the tile edge still shows as the button.
            var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(tile.transform, false);
            var icon = iconObject.GetComponent<Image>();
            icon.sprite = item.m_shared.m_icons != null && item.m_shared.m_icons.Length > 0 ? item.m_shared.m_icons[0] : null;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(8f, 8f);
            iconRect.offsetMax = new Vector2(-8f, -8f);
        }

        private static RectTransform CreateGridRoot(string name, Vector2 position)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(_panel.transform, false);
            var rect = root.GetComponent<RectTransform>();
            Place(rect, TopLeft, TopLeft, position, new Vector2(Columns * TileSize + (Columns - 1) * TileGap, 0f));
            return rect;
        }

        private static void CreatePagingButton(GUIManager gui, string name, string label, Vector2 position, float width,
            UnityAction onClick)
        {
            GameObject button = gui.CreateButton(label, _panel.transform, TopLeft, TopLeft, Vector2.zero, width, 34f);
            button.name = name;
            button.transform.SetParent(_panel.transform, false);
            Place(button.GetComponent<RectTransform>(), TopLeft, TopLeft, position, new Vector2(width, 34f));
            button.GetComponent<Button>().onClick.AddListener(onClick);
        }

        private static void ClearChildren(RectTransform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }

        private static void CreateHeader(string name, string label, Vector2 position, float width)
        {
            Text header = CreateText(GUIManager.Instance, name, label, new Vector2(width, 26f), 20, AccentColor,
                TextAnchor.UpperLeft, false);
            Place(header.rectTransform, TopLeft, TopLeft, position, new Vector2(width, 26f));
        }

        // A dark inset behind a read-only list, so the text reads cleanly on the wood.
        private static Text CreateInsetText(GUIManager gui, string name, Vector2 position, Vector2 size)
        {
            var inset = new GameObject(name + "_Inset", typeof(RectTransform), typeof(Image));
            inset.transform.SetParent(_panel.transform, false);
            inset.GetComponent<Image>().color = InsetColor;
            Place(inset.GetComponent<RectTransform>(), TopLeft, TopLeft, position, size);

            Text text = CreateText(gui, name, "", size - new Vector2(16f, 8f), 17, BodyColor, TextAnchor.UpperLeft, false);
            Place(text.rectTransform, TopLeft, TopLeft, position + new Vector2(8f, -4f), size - new Vector2(16f, 8f));
            return text;
        }

        // Positions a rect by its pivot, relative to the panel's top-left.
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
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

        private static Text CreateText(GUIManager gui, string name, string value, Vector2 size, int fontSize,
            Color color, TextAnchor alignment, bool title)
        {
            GameObject textObject = gui.CreateText(
                value,
                _panel.transform,
                TopLeft,
                TopLeft,
                Vector2.zero,
                title ? gui.NorseBold : gui.AveriaSerif,
                fontSize,
                color,
                false,
                Color.clear,
                size.x,
                size.y,
                false);
            textObject.name = name;
            textObject.transform.SetParent(_panel.transform, false);

            var text = textObject.GetComponent<Text>();
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }
    }

    // Closes the coop panel on Escape while it is open.
    internal sealed class CoopPanelRuntime : MonoBehaviour
    {
        private void Update()
        {
            if (CoopPanel.IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                CoopPanel.Close();
            }
        }
    }
}
