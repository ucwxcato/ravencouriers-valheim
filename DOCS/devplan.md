# RavenCouriers — Development Plan

> **Status:** Phase 1 implementation in progress, updated 2026-12-22. The repository now contains `src/RavenCouriers`, `tests/RavenCouriers.Tests`, `build.ps1`, the Unity AssetBundle project, and the Phase 0 `spike/RavenCouriers.Spike`. The current source registers a beehive-based `RC_Coop` with the bird-house visual and one fixed 8x7 native `Container`, opens a custom Jötunn coop panel, and implements the pure flight math. It also registers the non-stackable `RC_Letter` item and a Jötunn-framed parchment letter editor with a TextMeshPro input surface, embedded Arabella handwriting, right-click use from the player inventory, automatic item-level saving, one-way sealing with a character-name signature, and a `rc_letter` test command. The local test suite passes **20 tests** (`dotnet test tests/RavenCouriers.Tests/RavenCouriers.Tests.csproj`, run 2026-12-22). `dotnet build src/RavenCouriers/RavenCouriers.csproj --nologo` also succeeds, with reference-version conflict warnings and the existing `Plugin.Info` hiding warning. The owner confirmed letter-text persistence through save/quit/reload and drop/pickup on 2026-12-22. Sealing and signature behavior and the redesigned coop panel are source-complete but not yet gameplay-verified. The 2x bird-house visual and material fix are owner-confirmed in the normal view on 2026-12-22; worn/broken states and two-client behavior remain unverified. The player-addressed send loop, separate delivery/return timing config, one-coop/one-raven rule, Hugin-based visuals, and direct/box delivery are source-complete; end-to-end runtime verification is open.
>
> **Current milestone:** the first working send is a written `RC_Letter`; item stacks follow as the second send type. The current implementation spike has source for the item, editor, and sealing. Letter text in `ItemData.m_customData` is confirmed through save/reload inside the coop Container and drop/pickup; two-client persistence remains open. Phase 0 has two accepted carryovers into Phase 1: Hugin-based raven visibility/ZDO-time motion on the server and other clients, and one-coop-per-character persistence. The spike must be removed before a release build.
>
> **Environment:** the Gale test profile exists and is installed with BepInEx 5.4.23.6 and Jötunn 2.30.3.0 (observed in the profile files, not gameplay-verified). The running game reports **Valheim 1.0.31 (network version 42)** in its BepInEx log (2026-11-30 16:35). The local Steam manifest shows build 26948984 (`appmanifest_892970.acf`).
>
> **Purpose:** Give players a Valheim version of Ravencrest Couriers: trained ravens carry items between player-named coops, so players can send supplies and messages across a server without meeting in person.
>
> **Authority:** This is the canonical implementation plan for the RavenCouriers plugin. It owns the plugin identity, coop/raven/mailbox behavior, delivery state, network rules, configuration, verification, and release steps. Related plans: [DOCS/devplan-v0.2.0.md](devplan-v0.2.0.md) owns the 0.2.0 feature expansion (unread coop rune, audio, countdown/history, wax seals, wall parchment, multi-page books). It does not own CatosDragons, the catosaur.xyz website (its own AGENTS.md governs it), or the Conan Exiles original.
>
> **Target:** A BepInEx 5 / Harmony / Jötunn Valheim plugin, server-authoritative, deployed first to the Gale test profile `C:\Users\magni\AppData\Roaming\com.kesomannen.gale\valheim\profiles\Raven Couriers test profile` (exists; contains BepInEx core and the Jötunn plugin). Valheim 1.0.31 (network version 42, from the running game's BepInEx log; Steam build 26948984 in the local manifest). Target framework: **netstandard2.1**.
>
> **Concept source:** https://thraxerrrr.github.io/RavencrestCouriers/ (a Conan Exiles mod; the repo page reports MIT, to be confirmed against `license.txt` before any reuse). Concept only: no code, assets, or identifiers are copied from it.

## 0. Outcome

A server admin installs RavenCouriers. A player places their one coop, whose raven stands on the roof, names it, writes and seals a letter, and picks a known character on the server. The coop's raven delivers it to that character's raven box, or directly to an online character who has no box, then returns to the coop roof. Offline players can receive mail only when they have a box. Everything survives a server restart and is identical for every client. Item stacks are the second send type, using the outbox groundwork already present in the coop panel.

First letter flow complete when:

```text
player places RC_Coop and names it
  -> player places their one coop; its raven idles on the roof
  -> player writes and seals an RC_Letter and picks a known player
  -> server validates recipient, owner, raven at home, sealed payload, same-character send rule, and cooldown
  -> server resolves delivery: recipient box, online player without box, or unavailable
  -> server launches the flight (letter leaves the outbox)
  -> visible raven flies for SecondsToRecipient on every client when a visible delivery is required
  -> box recipient: server delivers to the box inbox; offline delivery is silent
  -> online player without box: visible raven flies to the player and delivers to their inventory
  -> raven returns to the sender's coop roof
  -> recipient reads the letter in their box or inventory
  -> server restart mid-flight resumes correctly without loss or duplication
```

## 1. Locked decisions

- **Server-authoritative.** All sends, flights, arrivals, and item transfers are decided by the server. Clients only request actions through RPC and render the result.
- **Valheim saves the state, ZDO holds the metadata.** Coop metadata (name, owner, raven-away state, active flight ID, departure time) lives in ZDO fields. Letters and items live in fixed slot ranges inside the coop's one native Valheim `Container` Inventory, saved by the native container save/load path, the same mechanism RuneStorage uses. No external database and no per-player local files for gameplay state.
- **Flight timing is computed from absolute server time.** A flight stores its departure time and duration. Every client computes the same visible position from those values, so the raven does not need per-frame network sync.
- **Jötunn is the framework.** Pieces, items, and console commands are registered through Jötunn, matching CatosDragons.
- **Player identity is the Valheim character/profile ID.** The recipient UI uses player character names, not account names. Each character has its own Valheim profile ID, which is used internally so two characters with the same name cannot be confused. Another character on the same account is a separate recipient. There are no clans in Valheim. Owner checks compare the stored owner player ID; the display name is the character's name at time of coop creation.
- **Valheim build permission governs placement.** Coops and mailboxes follow the normal building rules for the area they are placed in.
- **Coop base and visual (2026-11-30).** `RC_Coop` is cloned from `piece_beehive`, placed the same way as a bee's nest, and uses `RavenCouriers/assets/bird_house.glb` as its visual. The model is built into an AssetBundle in Unity 6000.0.75f1 (the version RuneStorage uses). Source: the `piece_beehive.prefab` filename in `ASSET-stuff\ValheimRIPyaml`; runtime name check is pending. The beehive has no storage, so the clone must add a `Container` and pass the save/reload test again. The chest clone passed with its inherited `Container`. The bird-house model is under a Creative Commons Attribution (CC BY) license, so it can ship with credit. Attribution record: title "Bird house"; author "moonomori" (https://sketchfab.com/moonomori); source https://sketchfab.com/3d-models/bird-house-677ba8fe57cc4dc9aeab95b19eff7d18 (title and author from Sketchfab's public oEmbed, 2026-11-30). License: "CC Attribution" as shown on the model page (owner-reported; no version given). The owner confirmed the model is unchanged. Release credit must list the license exactly as the model page shows it. **Runtime fix (2026-12-22):** the coop visual is scaled 2x to a 2.4 m raven-sized house. The cloned beehive's `LODGroup` is removed and its old particle systems are stopped and hidden, because the LODGroup was re-enabling the original `new`, `worn`, and `broken` renderers and causing the shattered, white-splotched appearance. The glTF materials are converted directly to Valheim's named `Custom/Piece` shader with explicit base-color, normal-map, culling, and weather-noise settings; no beehive shader or material is used.
- **Coop UI and storage (decided by the owner 2026-11-30).** The coop uses a custom inventory UI that follows RuneStorage's pattern: Jötunn `GUIManager.OnCustomGUIAvailable`, attached under `GUIManager.CustomGUIFront`, with Jötunn wood-panel, button, and input helpers. Persistence stays on the coop's one native `Container`, whose save/load path passed the Phase 0 test. The target UI presents that Container as separate sections (outbox, nest, inbox, in-flight) over fixed slot ranges. Separate `Inventory` objects would need a ZDO byte-array save path, which is not yet proven. RuneStorage lessons to carry over: a Jötunn scroll view already has a `VerticalLayoutGroup`, so do not add a conflicting layout group; resize the inner scroll rect and viewport as well as the canvas; set `m_dropPrefab` on any cloned item before delivering or dropping it; destroy the panel on scene change. The native Container window must not be the player's way in. The coop opens the custom panel instead. **Current source:** `CoopLayout` defines an 8x7 Container with 8 outbox slots, 1 nest slot, a configurable 4-32 slot inbox, and 8 flight slots. `CoopPanel` uses a 960x820 Valheim wood panel with 22-32 px headings, 15-19 px body text, 84 px item tiles, and 44 px paging buttons. It has 20-item player-inventory pages, 8-item inbox pages, outbox transfer/return, nest and in-flight summaries, and explicit empty states. The nest UI, letter controls, recipient picker, send action, and owner checks are not implemented. The panel uses paged grids rather than scroll lists because the earlier scroll lists did not scroll in game.
- **First send type is a letter (owner decision 2026-11-30).** The first working version sends a written letter: right-click a non-stackable `RC_Letter` to open a Jötunn parchment editor, write text, choose a known player, and send. The letter appears in the recipient's box inbox or, for an online player without a box, directly in their inventory. The raven carries it. Items follow as the second send type. The earlier "items only" MVP is superseded. A letter is an item (`RC_Letter`) whose text lives in `ItemData.m_customData`, so the text must survive save and reload inside the coop Container. **Editor direction (owner 2026-12-22):** it should look and feel like a physical letter, not a generic form: Valheim wood framing, warm parchment, dark ink, a wax-seal motif, and Arabella handwriting. The writing surface uses TextMeshPro so the embedded Arabella TTF renders directly and the caret stays aligned with the visible letterforms. Drafts are editable and save onto the item automatically. A Seal letter button records the local character name as a signature at the bottom in Arabella, then makes the letter read-only; sealing cannot be undone. An unsealed letter cannot enter the outbox or be sent. Sent/sealed letters open read-only. Text is capped at 2000 characters. Runtime persistence through save/quit/reload and drop/pickup was confirmed by the owner on 2026-12-22; two-client verification remains.
- **Letter recipe (owner decision 2026-12-22).** A blank `RC_Letter` is crafted directly in the player inventory for 1 wood and 1 feather, with no crafting station. The recipe produces one non-stackable letter. The `rc_letter` console command remains available for testing.
- **Player-addressed delivery (owner decision 2026-12-22).** The coop's recipient dropdown contains every character who has ever logged into this world, not only characters online now, and shows online/offline status. The registry persists across server restarts. The player-facing label is the character name; the RPC target is that character's Valheim profile ID, so duplicate names cannot misdirect a send. Delivery rules: an online player with a box receives a visible raven delivery to the box, an arrival effect, and the announcement "You received a letter in the mail."; an online player without a box gets a visible raven fly-to-player delivery into their inventory and the announcement "A raven delivered a letter to you."; an offline player with a box receives a silent box delivery and sees it on next login; an offline player without a box cannot be sent to, so the send is refused before launch and the letter stays in the outbox. Direct inventory delivery requires room and must never destroy a letter. The MVP assumes one delivery box per player; if multiple boxes are allowed, a primary-box rule is required.
- **Concept, not code.** Conan's features are reimplemented from the public concept. Valheim mechanics, names, and numbers are this plugin's own decisions.
- **Network compatibility: `EveryoneMustHaveMod`** (proposed, matching CatosDragons). Clients without the mod cannot load the custom pieces or items. Revisit only if a non-installing-player requirement appears.
- **Plugin identity (proposed, not yet collision-checked):** GUID `com.vhouseholds.ravencouriers`, name `RavenCouriers`, assembly `RavenCouriers.dll`, prefabs `RC_Coop`, `RC_Letter`, `RC_Mailbox`, `RC_Document`. The Phase 0 collision scan found no matches for the original names; `RC_Letter` was added after that scan and must be included in the next scan before deployment.

### Default in force — owner has not yet confirmed

These were open questions. The defaults below apply until the owner changes them. Changing any of them after Phase 1 requires updating this section and the affected tests.

- **Delivery scope: player-addressed and server-wide.** A coop can send to any player who has ever joined the current world, regardless of distance, subject to the online/offline and box rules above. No cross-server delivery.
- **Interception: loss drops items at the raven's last known position, and the sender receives a message.** This is implemented in Phase 2, not the MVP.
- **No costs in the MVP.** Crafting cost is deferred to Phase 3 tuning.
- **Single-item sends (owner decision 2026-12-22).** Each flight carries exactly one item unit. Clicking a stack to fill the outbox transfers one unit and leaves the rest in the player's inventory. The outbox can queue single items, but each send launches only one unit.
- **Per-recipient cooldown (owner decision 2026-12-22).** After a successful send, that sender character cannot send to the same recipient character for 90 seconds by default. Other recipients remain available immediately. The cooldown is per sender character and recipient character, not a global send lockout, and is enforced by the server.
- **No same-character sends (owner decision 2026-12-22).** The active character cannot send a letter or item to itself. A different character on the same account is allowed because it has a different Valheim character/profile ID. `AllowSelfSend` remains false.

## 2. Goals and non-goals

### Goals

- Placeable one-per-character coop with its own roof-perched raven, server-wide player-addressed letter and item delivery with visible flight where required.
- Letter-first MVP, then item deliveries and documents (notes, scrolls, books), mailboxes, raven leveling, detection mode, and client-side minimap tracking.
- Config values exposed through BepInEx and an admin console command.
- Save/reload and multiplayer correctness before any expansion.

### Explicitly out of scope

- Real-money or currency mechanics. Valheim has no currency in this plugin's design.
- Distance-based delivery limits (server-wide is the default; a range option is a Phase 3 tuning point, not a feature).
- Hostile raven AI, predators targeting ravens, or raven combat. Ravens only die from ordinary damage in Phase 2.
- Pixel-level replication of Conan's UI. Layout follows Valheim's native style.
- Cross-server delivery.
- Porting any Conan Exiles code or assets.

## 3. User experience / operational flow

1. **Place a coop.** Player crafts and places `RC_Coop` (crafting station and feat/recipe gating TBD in Phase 3). Coop asks for a name before it is usable.
2. **Raven is part of the coop.** Placing a coop creates its single raven on the roof. There is no raven item to find or nest. Each character may own one coop and therefore one raven. The perched raven uses Hugin's game model; it disappears while its flight is active and returns to the roof when the flight ends.
3. **Write, seal, and address a send.** Player writes and seals the letter, places it in the outbox, selects a known player from the dropdown, and presses "Send". The dropdown includes every player who has ever joined the world, marks online/offline status, and identifies which delivery path is available. Offline players without a box cannot be selected for a successful send. For the second send type, player places individual item units into the outbox slots; clicking a stack moves one unit and leaves the rest in the player inventory. Each Send launches only one unit. Feedback: a clear message when a send is refused and why.
4. **Resolve and launch the flight.** Server validates the sender, owner, raven at home, sealed payload, recipient, same-character send rule, and per-recipient cooldown, then resolves the delivery mode from the recipient's current online and box state. It moves the payload to the flight range and records the flight atomically. For an online player without a box, the destination is the player; otherwise it is the recipient's box.
5. **Flight.** A visible raven flies from the sender coop to the destination over `SecondsToRecipient` on every client when visible delivery is required. After delivery, it returns over `SecondsToReturn`.
6. **Arrival.** Server resolves the delivery exactly once: a box delivery goes into the box inbox, and an online recipient sees an arrival effect and "You received a letter in the mail."; an offline recipient gets no notification until they inspect the box. An online no-box delivery goes into the recipient's inventory with a visible raven flyby, an arrival effect, and "A raven delivered a letter to you." It then starts the return flight. If the resolved destination is unavailable or full, the payload returns to the sender without loss.
7. **Return and retrieve.** Raven returns to the sender's coop roof in the same duration. Sender sees "Raven returned". The recipient reads the letter from their box or directly from their inventory.

Refusal messages (MVP): not owner, raven already away, outbox empty, unsealed letter, recipient offline and has no raven box, recipient inventory full for direct delivery, destination box missing or unnamed, same-character send, inbox cannot accept delivery (see Section 5).

## 4. Architecture and ownership

### Proposed project tree

```text
RavenCouriers/
  DOCS/devplan.md                  (this plan)
  link-to-og-docs.txt              (existing, keep)
  build.ps1                        (builds and deploys to the Gale profile)
  src/RavenCouriers/
    RavenCouriers.csproj           (proposed; mirror CatosDragons after Phase 0 reconciliation)
    Plugin.cs                      (BepInPlugin, Jötunn dependency, config Setting helper, Harmony)
    Config/                        (typed config entries and validation)
    Coop/RavenCoop.cs              (coop state, name, owner, automatic raven, outbox, inbox)
    Coop/CoopRegistry.cs           (server-side box lookup by owner player ID)
    Players/KnownPlayerRegistry.cs (persistent player ID/name/last-seen directory for recipient picker)
    Flight/FlightRules.cs          (pure timing/position math, unit-testable)
    Flight/FlightService.cs        (server tick: launch, arrive, return)
    Flight/RavenVisual.cs          (Hugin-based perched/flying raven visual; procedural fallback)
    Flight/ArrivalEffect.cs        (visible delivery effect)
     Items/LetterItem.cs            (RC_Letter definition and m_customData text)
    Net/Rpc.cs                     (send request, recipient list, direct-delivery ack, notices)
    Commands/RcCommand.cs          (admin console command, Phase 2)
  tests/
    FlightRules.Tests              (pure math tests)
```

### Component responsibilities

| Component | Owns | Does not own |
|---|---|---|
| `RavenCoop` | Name, owner ID, raven home/away state, outbox, inbox, UI state | Flight timing, delivery decisions |
| `KnownPlayerRegistry` (server) | Persistent player ID, last known name, last-seen time; online status joined from current peers | Coop contents, item transfer |
| `CoopRegistry` (server) | Box lookup by owner player ID | Recipient history, flight timing |
| `FlightService` (server) | Recipient resolution, launch, arrival, return, persistence of in-flight state | Item definitions, UI |
| `FlightRules` | Pure math: position at time t, arrival time, return time | Any Valheim object |
| `RavenVisual` (client and server) | Visible raven object following the computed position | Authority over arrival |
| `Rpc` | Request/response messages | Validation logic (lives in the service) |
| Valheim `Inventory` / ZDO | Item storage and persistence | Business rules |

### Public contracts (proposed)

- RPC `RC_RequestSend(senderCoopZdo, recipientPlayerId, outboxSlot)`: server validates owner, raven at home, sealed payload, recipient, same-character send rule, and per-recipient cooldown; resolves the recipient's box and online state; and returns accepted or a refusal reason. The server reads the authoritative single item from the sender's coop Container.
- RPC `RC_RequestNest(coopZdo, ravenItemId)`: removed. Each coop owns its raven automatically; only `RC_RequestSend` is needed.
- RPC `RC_RequestRecipients()`: server replies with every known player (Valheim player ID, last known name, online/offline, and available delivery mode). A player enters the registry on their first successful login and remains there for the life of the world.

## 5. Data, lifecycle, and failure handling

### Coop persistence fields and native storage

`rc_name` exists in the current source. The remaining metadata fields are proposed and are not yet implemented. Letters and items share the fixed slot ranges in the coop's one native `Container`; the old `rc_outbox`, `rc_inbox`, and `rc_flight` separate-Inventory fields are superseded.

| Key / location | Type | Meaning / status |
|---|---|---|
| `rc_name` | ZDO string | Current code assigns a stable random placeholder such as `Coop 1234` when empty. Planned: validated player-entered name, required before use. |
| `rc_owner` | ZDO long | Proposed: owner Valheim player ID. Not implemented. |
| `rc_raven_away` | ZDO bool | Raven is away on a flight; the perched Hugin visual is hidden. Cleared when the raven returns. |
| Coop `Container` inventory | Native Valheim save | Current 8x7 inventory. Slot ranges: outbox 0-7, reserved nest 8 (unused), inbox starts at 9 with `InboxSlots` entries (default 16), then 8 flight slots. Letters and items are moved between these ranges, never copied. The raven itself is a coop visual, not an inventory item. |
| `rc_flight_id` | ZDO string | Proposed: active flight ID, or empty. Not implemented. |

### Known player registry and delivery resolution

`KnownPlayerRegistry` is persistent server/world data; it is not a per-player local file. Online status is runtime state and must never be persisted as "online".

| Field | Meaning |
|---|---|
| `playerId` | Stable Valheim character/profile ID. This is the internal send target; the dropdown displays the character name. |
| `lastKnownName` | Latest character name seen at login. Display only; never an address. |
| `lastSeenUtc` | Last login/logout observation, used only for display and diagnostics. |
| `deliveryBox` | Resolved from the coop owner's `rc_owner`; no box means direct-player delivery when online. |

Registry and routing rules:

- A player is added on their first successful login and remains in the dropdown for the life of the world, including after logout and server restart. Rename updates the display name without changing identity.
- The dropdown shows every known player, with current online/offline state. It must not include players who have never joined the world.
- Online + box: deliver to the box through the normal box path. Offline + box: deliver to the box silently; the recipient finds it on next login.
- Online + no box: a visible raven flies to the recipient and places the letter in their inventory. Offline + no box: reject before launch.
- Delivery mode and destination are resolved at launch. A later box placement or logout does not silently reroute an in-flight letter.
- Direct inventory delivery requires a valid recipient and room at arrival. If delivery cannot be completed, the whole payload returns to the sender and is never destroyed.
- **One coop and one raven per character (owner decision 2026-12-22).** A character may place only one coop. Each coop has exactly one raven, shown on the roof using Hugin's model. There is no separate raven item or nest inventory. The server enforces the one-coop limit and uses `KnownPlayerRegistry` to remember the surviving box; duplicate coops are removed with contents and the 10 wood cost dropped.

### Flight record (proposed)

| Field | Meaning |
|---|---|
| `flightId` | Unique ID (GUID). Used for idempotency. |
| `senderCoop` | Sender coop ZDO ID |
| `recipientPlayerId` | Stable target player ID, used for the dropdown and direct delivery |
| `deliveryMode` | `Box` or `PlayerInventory`, resolved at launch |
| `destCoop` | Recipient box ZDO ID when `deliveryMode` is `Box`; otherwise empty |
| `destPlayerName` | Last known name snapshot for display/logging only |
| `payload` | Not stored in the record. The letter or items move from the Container outbox range to its flight range at launch. |
| `departedAt` | Server time (seconds, stored as ms long like CatosDragons' `WriteTime`) |
| `outboundSec` / `returnSec` | Seconds for the item to reach the recipient and for the raven to return, captured independently at launch |
| `phase` | `outbound`, `delivered`, `returning`, `returned`, `lost` |

### State machine

```text
Home -> Outbound -> Delivered -> Returning -> Home
                |
                +-> Delivery refused -> Returning -> Home
```

Rules:

- **Launch** is atomic from the server's view: validate the recipient and resolve the delivery mode, move the letter or items from the Container outbox range to its flight range, write the flight record, set `rc_flight_id`, and set phase `outbound`, in one server-side step. If any step fails, nothing is removed. Offline + no box is refused here.
- **Arrival** is idempotent: a flight is marked `delivered` before its payload is moved into the resolved destination. A repeated tick on the same flight does nothing.
- **Delivery capacity:** a box delivery uses the configured inbox (16 slots by default, range 4-32). Direct delivery requires room in the recipient's inventory. If either cannot accept the whole payload, it returns to the sender's outbox with phase `returning` and a sender message. Payloads are never partially delivered and never destroyed.
- **Silent offline box delivery:** when the recipient is offline, no recipient-facing notification or sound is required. The letter waits in the box for their next login.
- **Restart recovery:** on server start, every coop with `rc_flight_id` is re-read. Position and phase are recomputed from absolute time. A flight whose arrival time has passed is delivered on the first tick.
- **Destroyed coop:** if the destination box is destroyed mid-flight, the flight returns to the sender with phase `returning`. If the sender coop is destroyed, its payload in flight is delivered to the resolved destination if possible and otherwise dropped at the destination box's position (or the recipient's position for direct delivery). The exact rule is a Phase 2 decision recorded in the test matrix.
- **Cleanup:** flight records are deleted only after phase `returned` or after the payload is delivered and the raven's return is complete.

## 6. Configuration, permissions, and integrations

### Configuration sketch (proposed, BepInEx `Setting` helper, matching CatosDragons)

```yaml
Flight:
  Flight:
  SecondsToRecipient: 10           # item reaches recipient; range 1..86400
  SecondsToReturn: 10              # raven flies home after delivery; range 1..86400
  DeliveryCheckSeconds: 1          # server tick for arrivals and returns; range 1..60
Coop:
  SendCooldownSeconds: 90            # per sender + recipient; range 0..3600
  InboxSlots: 16                    # range 4..32
  AllowSelfSend: false              # same-character sends refused; account alts are separate characters
Admin:
  AdminCommandName: "rc"            # Phase 2
```

Config entries are `IsAdminOnly = true` like CatosDragons. Values are clamped on load and logged when clamped.

### Permissions

- Owner: may load, send, rename, and retrieve from their own coop.
- Any player: may retrieve from a coop only if they are the owner (MVP). Mailbox deposit rules come in Phase 3.
- Admin: may run the admin console command (Phase 2).
- Admin check to be confirmed in Phase 0 against the installed Valheim API.

### Dependencies

- **Required:** Jötunn (`[BepInDependency(Jotunn.Main.ModGuid)]`). Version to be recorded in Phase 0.
- **Optional, Phase 3:** none planned. No optional integration is needed for the MVP.
- **Not used:** no dependency on CatosDragons or any other sibling mod.

## 7. Safety, security, and product constraints

- **Fail closed.** Any refused or unvalidated send leaves items in the outbox. Nothing is removed until every check passes.
- **Item integrity.** Items are moved, never copied. Launch removes from outbox and creates the flight in one step; arrival moves into inbox once per flight ID. A test must prove a flight cannot be delivered twice (see Section 8).
- **Owner-only actions** are checked on the server, never only in the client UI. A client that sends a request for a coop it doesn't own is refused and logged.
- **Input validation.** Coop names: 1 to 32 characters, trimmed, no control characters. Names are display text only; no name is used as an ID.
- **Rate limiting:** a successful send starts a 90-second cooldown for that sender and recipient pair. Sends to other recipients are allowed immediately. The server tracks and persists the pair cooldown in the world-keyed registry so restarts do not reset it.
- **Privacy:** messages and items are visible only to the owner. Admin commands do not display item contents.
- **Refusal behavior:** every refusal returns a reason code and a player-facing message; no silent failure.

## 8. Verification matrix

| Scenario | Expected result | Evidence required |
|---|---|---|
| Owner places one coop, its raven appears on the roof, writes a letter, sends to a known character with a box | Hugin-based raven idles on the roof, disappears for the flight, letter text is unchanged in the recipient box inbox after `SecondsToRecipient`, and the raven returns to the roof | Two-client test log + screenshots at launch, perched, and arrival |
| `RC_Coop` visual at full health and after wear/damage | Only the 2.4 m bird-house visual is visible; no beehive, bees, LOD fragments, or white material splotches appear | Owner-confirmed 2026-12-22 for normal view; worn/broken states + log check remain |
| Coop panel at 1440p and 1080p | Inventory, outbox, raven status, recipient dropdown, flight, and inbox are readable without overlap; paging and empty states work; Escape closes | Screenshots + click-through of every button + console check |
| Recipient dropdown after a player logs out and the server restarts | The player remains listed by stable player ID with last known name and correct offline state; players who never joined are absent | Before/after dropdown + server restart log |
| Online recipient has no raven box | A visible raven flies to that player and delivers the sealed letter into their inventory with text unchanged; the recipient sees "A raven delivered a letter to you." and an arrival effect | Two-client video/screenshots + inventory and text check |
| Online recipient has a raven box | Letter is delivered to the box through the normal box path; the recipient sees an arrival effect and "You received a letter in the mail." | Two-client log + inbox check |
| Stack of items moved to outbox | Exactly one unit enters the outbox; the remaining units stay in the player inventory; each send launches only one unit | Item counts before/after + test log |
| Sends to two recipients in succession | Both sends are allowed immediately; the 90-second cooldown applies separately to each recipient | Timestamps + test log |
| Same recipient within 90 seconds | Second send is refused with remaining cooldown; the item stays in the outbox | Refusal reason + outbox count + timer check |
| Same-character send | Refused; item stays in outbox | Test log with refusal reason |
| Second character on the same account | Allowed as a separate recipient | Two-character test log |
| Offline recipient has no raven box | Send is refused before launch and the letter remains in the sender's outbox | Test log with refusal reason + outbox count |
| Offline recipient has a raven box | Letter is delivered silently to the box and is waiting on next login | Two-client or offline-restart test + inbox check |
| Direct-to-inventory recipient has no room | Delivery is not destroyed or duplicated; the whole payload returns to the sender | Inventory-full test log + item count before/after |
| `RC_Letter` text save/reload and drop/pickup | Exact text in `ItemData.m_customData` survives the coop Container save/reload and a drop/pickup cycle; no item loss | Owner-confirmed 2026-12-22 for save/quit/reload and drop/pickup; two-client evidence still required |
| `RC_Letter` seal and signature | Sealing stores one signature, displays the signer's character name at the bottom in Arabella, locks editing, and refuses outbox/send for unsealed drafts | Before/after text + screenshot + persistence check |
| Owner places, loads, sends items to a known character | Items arrive through the resolved character/box delivery path after `SecondsToRecipient`; raven returns to sender coop roof | Two-client test log + screenshots at launch and arrival |
| Non-owner tries to send from a coop | Refused with reason; items stay in outbox | Test log with refusal code |
| Send with raven away | Refused; items stay in outbox | Test log |
| Send with empty outbox | Refused | Test log |
| Send to unnamed or destroyed coop | Refused, or returned to sender if destroyed mid-flight | Test log |
| Server restart mid-flight (before arrival) | Raven resumes at computed position; arrives on time | Restart test log |
| Server restart after arrival time but before tick | Items delivered exactly once on first tick | Restart test log + inbox count |
| Two sends fired in the same tick | Both launched or refused correctly; no item duplication | Unit test on FlightRules + multiplayer test log |
| Recipient box inbox full at arrival | Whole flight returned to sender outbox; no items lost | Test log + item count before/after |
| Client without mod joins (EveryoneMustHaveMod) | Connection refused with clear message | Client connection log |
| Config out-of-range value | Clamped and logged | Config file + log line |
| Second coop by the same character | Refused; if the server finds an older duplicate it is removed safely | Placement test + server log |
| Flight math at t=0, t=duration/2, t=duration | Positions and phase correct | Unit tests on `FlightRules` |

## 9. Phased checklist

### Phase 0 — Design lock and runtime spike

- [x] Gale test profile exists at `C:\Users\magni\AppData\Roaming\com.kesomannen.gale\valheim\profiles\Raven Couriers test profile`. **Installed:** BepInEx core and Jötunn plugin folders present (observed 2026-11-30).
- [x] Record the game, BepInEx, and Jötunn versions in this document. **Installed evidence:** Valheim Steam build 26948984 (`C:\Program Files (x86)\Steam\steamapps\appmanifest_892970.acf`), BepInEx 5.4.23.6 and Jötunn 2.30.3.0 (profile files). Recorded, not gameplay-verified.
- [x] Decide target framework: **netstandard2.1**, matching `CatosDragons/src/CatosDragons/CatosDragons.csproj`, which compiles against the same Valheim managed assemblies and Jötunn. Jötunn itself is built for .NET Framework 4.6.2 (checked in its assembly attribute); that is consumed, not rebuilt. **Compile proof:** `dotnet build src/RavenCouriers/RavenCouriers.csproj --nologo` succeeded on 2026-12-22 with warnings recorded in the Status line.
- [x] Reconcile DLL sources: game references come from the Steam managed folder (`valheim_data\Managed\assembly_valheim.dll`, with `Publicize`), and BepInEx and Jötunn come from the test profile. Hashes recorded at this check: `assembly_valheim.dll` `b885c68e…a3ba0`, `assembly_utils.dll` `9c732b3a…7b994e06`, `Jotunn.dll` `14ec6201…84c72ec`, `BepInEx.dll` `18caffd2…fb991e`, `0Harmony20.dll` `ee65b412…8f283f`. Installed evidence plus the successful 2026-12-22 plugin compile; runtime behavior still requires gameplay verification.
- [x] Scan installed profiles for collisions with the proposed GUID, assembly name, and prefab names `RC_*`. **Installed evidence:** no matches for `ravencourier`, `RC_Coop`, `RC_Raven`, `RC_Mailbox`, or `RC_Document` in any profile under `profiles\`.
- [x] Spike: a Jötunn custom piece (`RC_Coop`) can be placed, saved, and reloaded with a name stored in ZDO. **Registration confirmed in the game log (2026-11-30, RavenCouriers.Spike):** `RC_Coop` cloned from `piece_chest_wood`, base prefab found in `PrefabManager.Cache`. **Placed and persisted (2026-11-30, log):** the coop was placed, and its ZDO name and chest contents survived save, quit, and reload. Before reload: `zdoName='coop-7196' containerItems=0`. After reload: `ZDO name loaded as 'coop-7196'` and `containerItems=1`. Single-player only; server restart not tested. **Beehive variant (2026-11-30, log):** `RC_CoopHive`, cloned from `piece_beehive` with a Container added, was placed. Its ZDO name `coop-8191` and its container contents (`containerItems=0` before reload, `containerItems=1` after) survived save, quit, and reload. The chest coop's drop from 1 stack to 0 across sessions was the owner moving the Wood into the beehive coop by hand, not a loss (2026-11-30). **Partial evidence (RuneStorage):** a `CustomPiece` named clone of `piece_chest_wood` was placed in-game, and the user confirmed the ghost and placed model align (2026-10-18/19). Save/reload and the ZDO name are not yet proven in any mod.
- [x] Spike: cloned item data can be dropped and picked up without losing its custom data. **Finding (2026-11-30):** an item cloned from a prefab's `ItemData` threw `The Object you want to instantiate is null` on drop, because its `m_dropPrefab` was null. The spike now sets `m_dropPrefab`. Any Phase 1 code that clones item data must do the same. **Result (2026-11-30):** the failed drop **lost the item**. The next launch's `rc_spike_check` found 0 items. Phase 1 must not let a failed drop remove an item from inventory: validate and build the drop before removing it, and log a failure instead. **Retest result:** the fixed drop succeeded, and the item still carried `rc_spike=1` at the check after drop and pickup. This tested a vanilla Club clone, not `RC_Raven`, and did not cover save/reload. **Source-only evidence (CatosDragons):** `DragonCompanion.cs` says `ItemData.m_customData` survives pickup, clone, and drop. No runtime record found in its docs, so it is not yet proven.
- [x] Confirm the admin check API for the console command. **Installed evidence:** `ZNet.IsAdmin(String)`, `ZNet.PlayerIsAdmin(PlatformUserID)`, `ZNet.LocalPlayerIsAdminOrHost()`, and `ZNet.IsServer()` exist in `assembly_valheim.dll`. Runtime behavior not tested.
- [x] Decide item storage (replaces the ZDO byte-array spike). **Decision:** letters and items live in fixed slot ranges inside the coop's one native Valheim `Container` Inventory (outbox, nest, inbox, and flight), saved by the native container save/load path. ZDO holds only metadata. Installed evidence: `ZDO.Set(String, Byte[])` exists, but no round-trip has been proven, so the design avoids depending on it. RuneStorage's native `Container.Load` path is the same mechanism, and its save/reload is still open there.
- [ ] Spike: a procedural raven (primitives) created at runtime is visible on server and client and follows a position set from ZDO time. **Runtime result (2026-11-30, local client):** `rc_spike_raven` spawned a visible raven in front of the player. It rendered magenta, because Unity's default primitive material does not draw in Valheim's render pipeline. The real visual needs a Valheim-compatible material. Still untested: other clients and the server seeing it, and position driven by ZDO time.
- [x] **Gap closed (replaces the byte-array spike):** a custom piece's native `Container` contents persist across save, quit, and reload. Server restart recovery remains a Phase 2 test. RuneStorage's native `Container.Load` save/reload check is the same mechanism and is still open there. **Closed by the coop test (2026-11-30):** the chest's `Inventory` contents persisted across save, quit, and reload. The beehive clone also retained one test stack across save, quit, and reload. This proves native Container persistence, not letter `m_customData` persistence. Server restart is not yet tested.
- [x] **Verify:** every Phase 0 spike has a written result (pass, or fail with the fallback chosen). **Closed 2026-11-30:** the owner accepted moving two checks into Phase 1 verification: (1) the raven seen by other clients and the server, driven by ZDO time; (2) one-coop/raven persistence. Phase 1 implementation is now in progress; those two checks remain open.

### Phase 1 — Bounded MVP: one coop, one raven, letter first, flat flight time

- [x] **Done 2026-11-30:** project skeleton (`src/RavenCouriers`, `tests/RavenCouriers.Tests`) and `build.ps1`, which refuses to deploy while the spike is installed. Create the project skeleton per Section 4 and a build script that deploys the DLL to `C:\Users\magni\AppData\Roaming\com.kesomannen.gale\valheim\profiles\Raven Couriers test profile\BepInEx\plugins\RavenCouriers\`.
- [x] **Done 2026-11-30:** `Plugin.cs` with BepInPlugin, Jötunn dependency, `EveryoneMustHaveMod`, and the Section 6 config entries (admin-only).
- [ ] Implement `RC_Coop`: placeable one per character, name prompt, owner stored as character/profile ID, outbox, inbox, and one automatic raven. **Current source:** beehive-based piece registration, native 8x7 Container, bird-house visual, silent audio children, placeholder ZDO names, Hugin-based perched raven (source pending runtime verification), and server/client one-coop enforcement (source pending runtime verification) exist. The player name prompt and `rc_owner` remain open.
- [ ] Implement the one-per-character `RC_Coop` raven: perched Hugin visual on the roof, raven home/away ZDO state, and server/client one-coop enforcement. No `RC_Raven` item or nest slot is required.
- [x] **Done 2026-12-22:** verify `RC_Letter` text persistence at runtime. **Source present:** `Items/LetterItem.cs` registers the non-stackable item with the owner-provided `ParchmentLetter.png` icon and a matching parchment world-drop visual, `Items/LetterEditor.cs` provides the right-click Jötunn-framed parchment editor with a TextMeshPro input surface, embedded Arabella, 2000-character limit, automatic item-level saving, read-only support for sealed/non-player-inventory letters, and an inventory input patch so Escape closes only the letter. `RcLetterCommand` (`rc_letter`) remains available for test access. The player-facing inventory recipe was added on 2026-12-22. **Verified by owner 2026-12-22:** exact multi-line text and the item survive save/quit/reload inside the coop Container and a drop/pickup cycle. `m_dropPrefab` is set on created item data. Two-client persistence remains a separate open check.
- [ ] **Source implemented 2026-12-22; in-game verification pending:** seal and sign `RC_Letter`. An editable draft has a Seal letter button with a confirmation step. Sealing stores the local character name in `m_customData`, shows it at the bottom in Arabella, and locks the letter read-only. Unsealed letters are refused by the outbox, and `LetterItem.CanSend` is the required guard for the future dispatch path.
- [x] **Done 2026-11-30:** `FlightRules` (pure math): position at time t, arrival and return times, idempotent delivery. The combined `FlightRules` and `CoopLayout` suite passes 19 xUnit tests as of 2026-12-22 (`tests/RavenCouriers.Tests`).
- [x] **Implemented 2026-11-30; redesigned 2026-12-22:** custom coop panel (`CoopPanel`, `CoopInteraction`, `CoopLayout`) with paged player-item and inbox tiles, outbox transfer/return, nest and in-flight summaries, fixed slot ranges, Escape close, and the native Container window replaced by the custom panel. The 2026-12-22 layout uses the antislop during-mode rules: larger type and controls, clear section hierarchy, real empty states, and no dead recipient/send controls. It now also has a character-name recipient dropdown, one-unit outbox transfers, a Send button, and raven home/away status. This is source-complete groundwork, not gameplay verification; owner checks and multiplayer behavior remain open below.
- [ ] Implement the single-item outbox-to-launch step: validates owner, raven at home, sealed letter/payload (`LetterItem.CanSend`), recipient character, same-character send refusal, and per-recipient cooldown; resolves online/box delivery mode; removes exactly one unit from the outbox; and creates the flight record atomically. Offline + no box is refused before any item moves. The current panel source has one-unit outbox transfers, recipient picker, and Send action; runtime verification is open.
- [ ] Implement the server tick (`FlightService`): arrival into the recipient box or online recipient's inventory (idempotent by flight ID), silent offline box delivery, recipient announcement and arrival effect for online box delivery, direct-delivery announcement, and return to the coop roof. Direct delivery requires inventory room; failed delivery returns the whole payload without loss.
- [ ] Implement the delivery-capacity path: box inbox full or direct recipient inventory full returns the whole flight to the sender outbox with a message.
- [ ] Implement `RavenVisual`: Hugin-based raven that follows the computed position on every client, including a fly-to-player delivery when the recipient is online without a box. The perched Hugin raven idles on the coop roof and is hidden while the flight is active. Add the visible arrival effect used for online box and direct deliveries. The static coop bird-house visual and source for the Hugin/perched/flying/arrival visuals are implemented; runtime verification is open.
- [ ] Implement `KnownPlayerRegistry`: add each character on first successful login, persist character/profile ID, last known character name, last-seen time, primary box ZDO, and per-sender/per-recipient cooldown pairs for the life of the world; derive online/offline from current peers. Store it as server/world-keyed data, not per-player client files.
- [ ] Implement the recipient picker: dropdown of every known player with online/offline and available delivery mode. Offline + no box is visibly unavailable and cannot launch a send.
- [ ] Implement refusal messages for every refusal in Section 3.
- [ ] Implement the owner-only coop inventory retrieval path. Current local panel/outbox transfers have no owner check, and the inbox is read-only text rather than a retrieval UI.
- [ ] Carry-over from Phase 0: confirm the Hugin-based perched and flying raven is visible to other clients and the server, and that the one-coop/raven state survives restart. Test in a two-client session.
- [ ] Remove `spike/RavenCouriers.Spike` and its test-profile DLL before any real build ships. Its GUID must not reach a release.
- [x] **Verify:** the `FlightRules` and `CoopLayout` unit tests pass. `dotnet test tests/RavenCouriers.Tests/RavenCouriers.Tests.csproj` passed 20/20 tests on 2026-12-22.
- [ ] **Verify in game:** two-client manual tests cover the letter loop, letter text persistence, recipient-directory persistence, online no-box visible delivery, offline no-box refusal, offline box silence, online box delivery, direct-inventory-full handling, refusal paths, the later item happy path, and the inbox-full row. Record evidence in this plan's Status line.

### Phase 2 — Integration and hardening

- [ ] Persist and recover flights across server restart (ZDO re-read, absolute-time recompute).
- [ ] Implement raven health and damage: any ordinary damage kills a flying raven.
- [ ] Implement loss: raven killed mid-flight drops its items at the last known position (computed from flight time) as Valheim item drops, and the sender receives a message. Items are not dropped twice if the raven dies twice.
- [ ] Implement destroyed-coop handling per Section 5 and record the exact rule in the matrix.
- [ ] Implement the admin console command (`rc`) for config get/set and flight inspection. Admin-only check per Phase 0.
- [ ] Implement the `EveryoneMustHaveMod` connection refusal message check.
- [ ] Config validation and clamp logging.
- [ ] **Verify:** restart mid-flight and restart after arrival tests pass. Kill-in-transit test drops items once at the correct position. Abuse tests (non-owner send, spoofed destination, double-send) are refused with logged reasons. Matrix rows for restart, abuse, and config pass with evidence.

### Phase 3 — Expansion and polish (only after Phase 2 passes)

- [ ] Documents: `RC_Document` for notes, scrolls, and books. Text entry via Valheim's text input dialog (confirm the API in Phase 0). Text stored in item custom data. Scroll seal and page navigation per the concept.
- [ ] Mailboxes (`RC_Mailbox`): crafted at a crafting station (TBD); lock toggle; deposit-only for non-owners (up to 5 items per deposit); owner can take out; "accept bird delivery" checkbox that refuses bird deliveries when off.
- [ ] Raven leveling: levels 0 to 20; one point per level, spent on travel speed, carry weight, or detection range. Starting XP values (proposed, to tune): 100 XP per delivery, 50 XP per hour in the raven's equipped slot (Valheim has no shoulder slot; equipped slot choice TBD).
- [ ] Carry weight effect: slower flight above 50% weight, using Valheim item weights (threshold TBD).
- [ ] Detection mode for placed ravens: sound when a player enters the configured radius (server-side proximity check; config `DetectionRadiusMeters`).
- [ ] Client-only minimap tracking for ravens: pin toggles per player; admin config for tracking players, NPCs, and birds. Default: birds only.
- [ ] Optional: replace the Hugin visual with a custom Blender-modeled raven AssetBundle.
- [ ] **Verify:** each feature has its own matrix rows and a two-client test. No feature is marked complete without evidence. Save/load of all new state is tested.

### Phase 4 — Release

- [ ] Write `README.md` with install steps, dependencies, server/client requirements, and config keys.
- [ ] Credit the bird-house model under CC BY in the README and the catosaur.xyz entry: author, title, Sketchfab link, license and version, and any changes made. Ship the Arabella font's 1001Fonts EULA (`Arabella-EULA.txt`) with the release; the build script already copies it beside the DLL. The owner reports redistribution permission (2026-12-22).
- [ ] Build a release ZIP with the DLL, manifest, icon, and README. Do not include the Gale profile.
- [ ] Add the mod to the catosaur.xyz site per its own AGENTS.md: edit `mods/mods.json`, run `python scripts/build-mods-data.py`, add a 256×256 WebP icon to `mods/assets/icons/` and `site/assets/icons/`, and keep the `site/index.html` mod strip in sync. Local source: `C:\Users\magni\Documents\catosaur-xyz-website`.
- [ ] Update this plan's Status line with the released version and test evidence.
- [ ] **Verify:** a fresh Gale profile installs the release ZIP and loads it with no errors; the catosaur.xyz catalogue shows the mod with its icon.

## 10. Open tuning points

- **Flight duration defaults (10 s to recipient, 10 s return):** tune independently in config.
- **Inbox size (16 slots) and outbox size (8 stacks):** tune after first playtest.
- **Leveling XP values and carry-weight threshold:** Phase 3; tune with real playtest data.
- **Mailbox capacity:** not yet set; pick a value in Phase 3.
- **Crafting recipes and feat/station gating:** the letter is crafted in the inventory for 1 wood and 1 feather (decided 2026-12-22). Coop and future recipe gating remains open for Phase 3.
- **Destroyed-coop rule:** the Section 5 default is a proposal; confirm in Phase 2.
- **Equipped slot for the leveling XP stream:** Valheim has no shoulder slot; choose in Phase 3.
