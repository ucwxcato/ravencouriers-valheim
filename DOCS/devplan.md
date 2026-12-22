# RavenCouriers — Development Plan

> **Status:** Phase 1 implementation in progress, updated 2026-12-22. The repository now contains `src/RavenCouriers`, `tests/RavenCouriers.Tests`, `build.ps1`, the Unity AssetBundle project, and the Phase 0 `spike/RavenCouriers.Spike`. The current source registers a beehive-based `RC_Coop` with the bird-house visual and one fixed 8x7 native `Container`, opens a custom Jötunn coop panel, and implements the pure flight math. It also registers the non-stackable `RC_Letter` item and a Jötunn-framed parchment letter editor with a TextMeshPro input surface, embedded Arabella handwriting, right-click use from the player inventory, automatic item-level saving, and a `rc_letter` test command. The local test suite passes **19 tests** (`dotnet test tests/RavenCouriers.Tests/RavenCouriers.Tests.csproj`, run 2026-12-22). `dotnet build src/RavenCouriers/RavenCouriers.csproj --nologo` also succeeds, with reference-version conflict warnings and the existing `Plugin.Info` hiding warning. Source presence and a successful compile are not gameplay verification: the letter editor and the current coop panel have not yet been recorded as passing in-game or two-client tests, and no end-to-end send, flight, delivery, or return loop is implemented.
>
> **Current milestone:** the first working send is a written `RC_Letter`; item stacks follow as the second send type. The current implementation spike has source for the item and editor; runtime proof remains that letter text in `ItemData.m_customData` survives save/reload inside the coop Container and drop/pickup. Phase 0 has two accepted carryovers into Phase 1: procedural raven visibility/ZDO-time motion on the server and other clients, and custom `RC_Raven` item data through drop and pickup. The spike must be removed before a release build.
>
> **Environment:** the Gale test profile exists and is installed with BepInEx 5.4.23.6 and Jötunn 2.30.3.0 (observed in the profile files, not gameplay-verified). The running game reports **Valheim 1.0.31 (network version 42)** in its BepInEx log (2026-11-30 16:35). The local Steam manifest shows build 26948984 (`appmanifest_892970.acf`).
>
> **Purpose:** Give players a Valheim version of Ravencrest Couriers: trained ravens carry items between player-named coops, so players can send supplies and messages across a server without meeting in person.
>
> **Authority:** This is the canonical implementation plan for the RavenCouriers plugin. It owns the plugin identity, coop/raven/mailbox behavior, delivery state, network rules, configuration, verification, and release steps. It does not own CatosDragons, the catosaur.xyz website (its own AGENTS.md governs it), or the Conan Exiles original.
>
> **Target:** A BepInEx 5 / Harmony / Jötunn Valheim plugin, server-authoritative, deployed first to the Gale test profile `C:\Users\magni\AppData\Roaming\com.kesomannen.gale\valheim\profiles\Raven Couriers test profile` (exists; contains BepInEx core and the Jötunn plugin). Valheim 1.0.31 (network version 42, from the running game's BepInEx log; Steam build 26948984 in the local manifest). Target framework: **netstandard2.1**.
>
> **Concept source:** https://thraxerrrr.github.io/RavencrestCouriers/ (a Conan Exiles mod; the repo page reports MIT, to be confirmed against `license.txt` before any reuse). Concept only: no code, assets, or identifiers are copied from it.

## 0. Outcome

A server admin installs RavenCouriers. A player places a coop, names it, nests a raven, writes a letter, picks another coop on the server, and sends. The raven visibly flies to the destination, the letter waits in that coop's inbox, and the raven flies back to its own coop. Everything survives a server restart and is identical for every client. Item stacks are the second send type, using the outbox groundwork already present in the coop panel.

First letter flow complete when:

```text
player places RC_Coop and names it
  -> player nests RC_Raven in that coop
  -> player writes an RC_Letter and picks a destination coop
  -> server validates and launches the flight (letter leaves the outbox)
  -> visible raven flies for FlightDurationSeconds on every client
  -> server delivers the letter to the destination inbox on arrival
  -> raven returns to the sender's nest
  -> recipient opens the coop, takes the letter, and reads its text
  -> server restart mid-flight resumes correctly without loss or duplication
```

## 1. Locked decisions

- **Server-authoritative.** All sends, flights, arrivals, and item transfers are decided by the server. Clients only request actions through RPC and render the result.
- **Valheim saves the state, ZDO holds the metadata.** Coop metadata (name, owner, nest, active flight ID, departure time) lives in ZDO fields. Letters and items live in fixed slot ranges inside the coop's one native Valheim `Container` Inventory, saved by the native container save/load path, the same mechanism RuneStorage uses. No external database and no per-player local files for gameplay state.
- **Flight timing is computed from absolute server time.** A flight stores its departure time and duration. Every client computes the same visible position from those values, so the raven does not need per-frame network sync.
- **Jötunn is the framework.** Pieces, items, and console commands are registered through Jötunn, matching CatosDragons.
- **Player identity is the Valheim player ID.** There are no clans in Valheim. Owner checks compare the stored owner player ID; the display name is the player's name at time of coop creation.
- **Valheim build permission governs placement.** Coops and mailboxes follow the normal building rules for the area they are placed in.
- **Coop base and visual (2026-11-30).** `RC_Coop` is cloned from `piece_beehive`, placed the same way as a bee's nest, and uses `RavenCouriers/assets/bird_house.glb` as its visual. The model is built into an AssetBundle in Unity 6000.0.75f1 (the version RuneStorage uses). Source: the `piece_beehive.prefab` filename in `ASSET-stuff\ValheimRIPyaml`; runtime name check is pending. The beehive has no storage, so the clone must add a `Container` and pass the save/reload test again. The chest clone passed with its inherited `Container`. The bird-house model is under a Creative Commons Attribution (CC BY) license, so it can ship with credit. Attribution record: title "Bird house"; author "moonomori" (https://sketchfab.com/moonomori); source https://sketchfab.com/3d-models/bird-house-677ba8fe57cc4dc9aeab95b19eff7d18 (title and author from Sketchfab's public oEmbed, 2026-11-30). License: "CC Attribution" as shown on the model page (owner-reported; no version given). The owner confirmed the model is unchanged. Release credit must list the license exactly as the model page shows it.
- **Coop UI and storage (decided by the owner 2026-11-30).** The coop uses a custom inventory UI that follows RuneStorage's pattern: Jötunn `GUIManager.OnCustomGUIAvailable`, attached under `GUIManager.CustomGUIFront`, with Jötunn wood-panel, button, and input helpers. Persistence stays on the coop's one native `Container`, whose save/load path passed the Phase 0 test. The target UI presents that Container as separate sections (outbox, nest, inbox, in-flight) over fixed slot ranges. Separate `Inventory` objects would need a ZDO byte-array save path, which is not yet proven. RuneStorage lessons to carry over: a Jötunn scroll view already has a `VerticalLayoutGroup`, so do not add a conflicting layout group; resize the inner scroll rect and viewport as well as the canvas; set `m_dropPrefab` on any cloned item before delivering or dropping it; destroy the panel on scene change. The native Container window must not be the player's way in. The coop opens the custom panel instead. **Current source:** `CoopLayout` defines an 8x7 Container with 8 outbox slots, 1 nest slot, a configurable 4-32 slot inbox, and 8 flight slots. `CoopPanel` has paged player-item icons, outbox transfer/return, and read-only inbox/in-flight text. The nest UI, letter controls, destination picker, send action, and owner checks are not implemented. The panel replaces scroll lists because they did not scroll in game.
- **First send type is a letter (owner decision 2026-11-30).** The first working version sends a written letter: right-click a non-stackable `RC_Letter` to open a Jötunn parchment editor, write text, choose a destination coop, and send. The letter appears in the recipient's coop inbox, and the raven carries it. Items follow as the second send type. The earlier "items only" MVP is superseded. A letter is an item (`RC_Letter`) whose text lives in `ItemData.m_customData`, so the text must survive save and reload inside the coop Container. **Editor direction (owner 2026-12-22):** it should look and feel like a physical letter, not a generic form: Valheim wood framing, warm parchment, dark ink, a wax-seal motif, and Arabella handwriting. The writing surface uses TextMeshPro so the embedded Arabella TTF renders directly and the caret stays aligned with the visible letterforms. Drafts are editable and save onto the item automatically; sent/sealed letters open read-only. Text is capped at 2000 characters. Runtime persistence is not yet verified.
- **Concept, not code.** Conan's features are reimplemented from the public concept. Valheim mechanics, names, and numbers are this plugin's own decisions.
- **Network compatibility: `EveryoneMustHaveMod`** (proposed, matching CatosDragons). Clients without the mod cannot load the custom pieces or items. Revisit only if a non-installing-player requirement appears.
- **Plugin identity (proposed, not yet collision-checked):** GUID `com.vhouseholds.ravencouriers`, name `RavenCouriers`, assembly `RavenCouriers.dll`, prefabs `RC_Coop`, `RC_Raven`, `RC_Letter`, `RC_Mailbox`, `RC_Document`. The Phase 0 collision scan found no matches for the original names; `RC_Letter` was added after that scan and must be included in the next scan before deployment.

### Default in force — owner has not yet confirmed

These were open questions. The defaults below apply until the owner changes them. Changing any of them after Phase 1 requires updating this section and the affected tests.

- **Delivery scope: server-wide.** A coop can send to any other coop on the same server regardless of distance.
- **Interception: loss drops items at the raven's last known position, and the sender receives a message.** This is implemented in Phase 2, not the MVP.
- **No costs and no cooldowns in the MVP.** Crafting cost and per-send cooldowns are deferred to Phase 3 tuning.

## 2. Goals and non-goals

### Goals

- Placeable coop, nestable raven, server-wide letter and item delivery with visible flight.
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
2. **Nest a raven.** Player interacts with the coop, drags a raven item into the nest slot, and presses "Nest". A raven must be nested to send. Coops have one nest slot in the MVP.
3. **Write and address a send.** Player writes the letter text, places the resulting `RC_Letter` in the outbox, selects a destination coop from the server-wide list (sorted by name), and presses "Send". For the second send type, player loads up to 8 item stacks into the outbox slots and follows the same addressing and send flow. Feedback: a clear message when a send is refused and why.
4. **Flight.** Server removes the letter or items from the outbox, records the flight, and spawns a visible raven that moves from the sender coop to the destination coop over `FlightDurationSeconds`.
5. **Arrival.** Server moves the letter or items into the destination's inbox, plays a bird sound on the destination coop, and starts the return flight.
6. **Return.** Raven returns to the sender's nest in the same duration. Sender sees "Raven returned".
7. **Retrieve.** Recipient opens the coop and takes the letter or items from the inbox; opening a letter shows its preserved text.

Refusal messages (MVP): not owner, no raven nested, raven already flying, outbox empty, destination missing or unnamed, self-send, inbox cannot accept delivery (see Section 5).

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
    Coop/RavenCoop.cs              (coop state, name, owner, nest, outbox, inbox)
    Coop/CoopRegistry.cs           (server-side list of coops for destination picker)
    Flight/FlightRules.cs          (pure timing/position math, unit-testable)
    Flight/FlightService.cs        (server tick: launch, arrive, return)
    Flight/RavenVisual.cs          (procedural raven visual; Phase 3 swaps to AssetBundle)
    Items/RavenItem.cs             (raven item definition, level data later)
     Items/LetterItem.cs            (RC_Letter definition and m_customData text)
    Net/Rpc.cs                     (send request, nest request, destination list)
    Commands/RcCommand.cs          (admin console command, Phase 2)
  tests/
    FlightRules.Tests              (pure math tests)
```

### Component responsibilities

| Component | Owns | Does not own |
|---|---|---|
| `RavenCoop` | Name, owner ID, nest, outbox, inbox, UI state | Flight timing, delivery decisions |
| `FlightService` (server) | Launch, arrival, return, persistence of in-flight state | Item definitions, UI |
| `FlightRules` | Pure math: position at time t, arrival time, return time | Any Valheim object |
| `RavenVisual` (client and server) | Visible raven object following the computed position | Authority over arrival |
| `Rpc` | Request/response messages | Validation logic (lives in the service) |
| Valheim `Inventory` / ZDO | Item storage and persistence | Business rules |

### Public contracts (proposed)

- RPC `RC_RequestSend(coopZdo, destinationZdo, payload)`: server validates owner, nest, outbox contents, destination, and self-send. `payload` identifies the letter or item package being sent; the server reads authoritative contents from the coop Container. Reply: accepted or refused with reason code.
- RPC `RC_RequestNest(coopZdo, ravenItemId)`: server validates owner and that the coop has no raven nested or flying.
- RPC `RC_RequestDestinations()`: server replies with the list of named coops (ZDO id, name, owner name).

## 5. Data, lifecycle, and failure handling

### Coop persistence fields and native storage

`rc_name` exists in the current source. The remaining metadata fields are proposed and are not yet implemented. Letters and items share the fixed slot ranges in the coop's one native `Container`; the old `rc_outbox`, `rc_inbox`, and `rc_flight` separate-Inventory fields are superseded.

| Key / location | Type | Meaning / status |
|---|---|---|
| `rc_name` | ZDO string | Current code assigns a stable random placeholder such as `Coop 1234` when empty. Planned: validated player-entered name, required before use. |
| `rc_owner` | ZDO long | Proposed: owner Valheim player ID. Not implemented. |
| `rc_nest` | ZDO string | Proposed: nested raven instance ID, or empty. Not implemented. |
| Coop `Container` inventory | Native Valheim save | Current 8x7 inventory. Slot ranges: outbox 0-7, nest 8, inbox starts at 9 with `InboxSlots` entries (default 16), then 8 flight slots. Letters and items are moved between these ranges, never copied. |
| `rc_flight_id` | ZDO string | Proposed: active flight ID, or empty. Not implemented. |

### Flight record (proposed)

| Field | Meaning |
|---|---|
| `flightId` | Unique ID (GUID). Used for idempotency. |
| `senderCoop`, `destCoop` | ZDO IDs |
| `payload` | Not stored in the record. The letter or items move from the Container outbox range to its flight range at launch. |
| `departedAt` | Server time (seconds, stored as ms long like CatosDragons' `WriteTime`) |
| `durationSec` | One-way flight time, from config, captured at launch |
| `phase` | `outbound`, `delivered`, `returning`, `returned`, `lost` |

### State machine

```text
Nested -> Outbound -> Delivered -> Returning -> Nested
                |
                +-> Lost (Phase 2) -> Drop at last known position -> Nested
```

Rules:

- **Launch** is atomic from the server's view: move the letter or items from the Container outbox range to its flight range, write the flight record, set `rc_flight_id`, and set phase `outbound`, in one server-side step. If any step fails, nothing is removed.
- **Arrival** is idempotent: a flight is marked `delivered` before its payload is moved into the destination inbox. A repeated tick on the same flight does nothing.
- **Inbox capacity:** the configured inbox has 16 slots by default (range 4-32). If the payload cannot fit at arrival, the whole flight is returned to the sender's outbox with phase `returning` and a sender message. Payloads are never partially delivered and never destroyed.
- **Restart recovery:** on server start, every coop with `rc_flight_id` is re-read. Position and phase are recomputed from absolute time. A flight whose arrival time has passed is delivered on the first tick.
- **Destroyed coop:** if the destination coop is destroyed mid-flight, the flight returns to the sender with phase `returning`. If the sender coop is destroyed, its payload in flight is delivered to the destination if possible and otherwise dropped at the destination coop's position. The exact rule is a Phase 2 decision recorded in the test matrix.
- **Cleanup:** flight records are deleted only after phase `returned` or after the payload is delivered and the raven's return is complete.

## 6. Configuration, permissions, and integrations

### Configuration sketch (proposed, BepInEx `Setting` helper, matching CatosDragons)

```yaml
Flight:
  FlightDurationSeconds: 300        # one-way; range 5..86400; return takes the same time
  DeliveryCheckSeconds: 5           # server tick for arrivals and returns; range 1..60
Coop:
  OutboxMaxEntries: 8               # item stacks per send; range 1..16
  InboxSlots: 16                    # range 4..32
  AllowSelfSend: false              # refused in the MVP
Admin:
  AdminCommandName: "rc"            # Phase 2
```

Config entries are `IsAdminOnly = true` like CatosDragons. Values are clamped on load and logged when clamped.

### Permissions

- Owner: may nest, load, send, rename, and retrieve from their own coop.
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
- **Rate limiting:** not needed in the MVP (no costs or cooldowns). Revisit if send spam appears in playtests.
- **Privacy:** messages and items are visible only to the owner. Admin commands do not display item contents.
- **Refusal behavior:** every refusal returns a reason code and a player-facing message; no silent failure.

## 8. Verification matrix

| Scenario | Expected result | Evidence required |
|---|---|---|
| Owner places, names, nests, writes a letter, sends to another coop | Letter text is unchanged in destination inbox after `FlightDurationSeconds`; raven returns to sender nest | Two-client test log + screenshots at launch and arrival |
| `RC_Letter` text save/reload and drop/pickup | Exact text in `ItemData.m_customData` survives the coop Container save/reload and a drop/pickup cycle; no item loss | Before/after text and item counts + test log |
| Owner places, names, nests, loads, sends items to another coop | Items arrive in destination inbox after `FlightDurationSeconds`; raven returns to sender nest | Two-client test log + screenshots at launch and arrival |
| Non-owner tries to send from a coop | Refused with reason; items stay in outbox | Test log with refusal code |
| Send with no raven nested | Refused; items stay in outbox | Test log |
| Send with empty outbox | Refused | Test log |
| Send to self (AllowSelfSend false) | Refused | Test log |
| Send to unnamed or destroyed coop | Refused, or returned to sender if destroyed mid-flight | Test log |
| Server restart mid-flight (before arrival) | Raven resumes at computed position; arrives on time | Restart test log |
| Server restart after arrival time but before tick | Items delivered exactly once on first tick | Restart test log + inbox count |
| Two sends fired in the same tick | Both launched or refused correctly; no item duplication | Unit test on FlightRules + multiplayer test log |
| Destination inbox full at arrival | Whole flight returned to sender outbox; no items lost | Test log + item count before/after |
| Client without mod joins (EveryoneMustHaveMod) | Connection refused with clear message | Client connection log |
| Config out-of-range value | Clamped and logged | Config file + log line |
| Save and reload with coop holding items and raven nested | State identical after reload | Save/load test with item inventory compare |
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
- [x] **Verify:** every Phase 0 spike has a written result (pass, or fail with the fallback chosen). **Closed 2026-11-30:** the owner accepted moving two checks into Phase 1 verification: (1) the procedural raven seen by other clients and the server, and driven by ZDO time; (2) the `RC_Raven` custom item (not the vanilla clone) keeping `m_customData` through drop and pickup. Phase 1 implementation is now in progress; those two checks remain open.

### Phase 1 — Bounded MVP: one coop, one raven, letter first, flat flight time

- [x] **Done 2026-11-30:** project skeleton (`src/RavenCouriers`, `tests/RavenCouriers.Tests`) and `build.ps1`, which refuses to deploy while the spike is installed. Create the project skeleton per Section 4 and a build script that deploys the DLL to `C:\Users\magni\AppData\Roaming\com.kesomannen.gale\valheim\profiles\Raven Couriers test profile\BepInEx\plugins\RavenCouriers\`.
- [x] **Done 2026-11-30:** `Plugin.cs` with BepInPlugin, Jötunn dependency, `EveryoneMustHaveMod`, and the Section 6 config entries (admin-only).
- [ ] Implement `RC_Coop`: placeable, name prompt, owner stored as player ID, nest slot, outbox, inbox. **Current source:** beehive-based piece registration, native 8x7 Container, bird-house visual, silent audio children, and placeholder ZDO names exist. The player name prompt, `rc_owner`, and nest behavior remain open.
- [ ] Implement `RC_Raven` item: nestable into the coop's nest slot; level 0 only.
- [ ] **Current implementation spike:** verify `RC_Letter` text persistence at runtime. **Source present:** `Items/LetterItem.cs` registers the non-stackable item with the owner-provided `ParchmentLetter.png` icon and a matching parchment world-drop visual, `Items/LetterEditor.cs` provides the right-click Jötunn-framed parchment editor with a TextMeshPro input surface, embedded Arabella, 2000-character limit, automatic item-level saving, read-only support for sealed/non-player-inventory letters, and an inventory input patch so Escape closes only the letter. `RcLetterCommand` (`rc_letter`) provides test access until the recipe is designed. **Still required:** in-game proof that exact multi-line text and the item survive save/quit/reload inside the coop Container and a drop/pickup cycle. Set `m_dropPrefab` on any cloned item data.
- [x] **Done 2026-11-30:** `FlightRules` (pure math): position at time t, arrival and return times, idempotent delivery. The combined `FlightRules` and `CoopLayout` suite passes 19 xUnit tests as of 2026-12-22 (`tests/RavenCouriers.Tests`).
- [x] **Implemented 2026-11-30:** custom coop panel (`CoopPanel`, `CoopInteraction`, `CoopLayout`) with paged player-item icons, outbox transfer/return, read-only inbox/in-flight text, fixed slot ranges, Escape close, and the native Container window replaced by the custom panel. This is source-complete groundwork, not gameplay verification; owner checks and multiplayer behavior remain open below.
- [ ] Implement the letter-first outbox-to-launch step: validates owner, nest, letter/payload, destination, self-send; moves the payload to the flight range and creates the flight record atomically. The current panel only moves item stacks between the local player and the outbox; it does not launch a send.
- [ ] Implement the server tick (`FlightService`): arrival, delivery into inbox (idempotent by flight ID), return to nest.
- [ ] Implement the inbox-full path: whole flight returned to sender outbox with a message.
- [ ] Implement `RavenVisual`: procedural raven that follows the computed position on every client. The static coop bird-house visual is implemented; the flying raven is not.
- [ ] Implement the destination picker: server-wide list of named coops, sorted by name.
- [ ] Implement refusal messages for every refusal in Section 3.
- [ ] Implement the owner-only coop inventory retrieval path. Current local panel/outbox transfers have no owner check, and the inbox is read-only text rather than a retrieval UI.
- [ ] Carry-over from Phase 0: confirm the procedural raven is visible to other clients and the server, and that `RC_Raven` (the custom item, not a vanilla clone) keeps `m_customData` through drop and pickup. Test in a two-client session.
- [ ] Remove `spike/RavenCouriers.Spike` and its test-profile DLL before any real build ships. Its GUID must not reach a release.
- [x] **Verify:** the `FlightRules` and `CoopLayout` unit tests pass. `dotnet test tests/RavenCouriers.Tests/RavenCouriers.Tests.csproj` passed 19/19 tests on 2026-12-22.
- [ ] **Verify in game:** two-client manual tests cover the letter loop, letter text persistence, refusal paths, the later item happy path, and the inbox-full row. Record evidence in this plan's Status line.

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
- [ ] Replace the procedural raven with a Blender-modeled AssetBundle, following the workflow in `ASSETS-Repo\DOCS` (read the current guide before starting).
- [ ] **Verify:** each feature has its own matrix rows and a two-client test. No feature is marked complete without evidence. Save/load of all new state is tested.

### Phase 4 — Release

- [ ] Write `README.md` with install steps, dependencies, server/client requirements, and config keys.
- [ ] Credit the bird-house model under CC BY in the README and the catosaur.xyz entry: author, title, Sketchfab link, license and version, and any changes made. Ship the Arabella font's 1001Fonts EULA (`Arabella-EULA.txt`) with the release; the build script already copies it beside the DLL. The owner reports redistribution permission (2026-12-22).
- [ ] Build a release ZIP with the DLL, manifest, icon, and README. Do not include the Gale profile.
- [ ] Add the mod to the catosaur.xyz site per its own AGENTS.md: edit `mods/mods.json`, run `python scripts/build-mods-data.py`, add a 256×256 WebP icon to `mods/assets/icons/` and `site/assets/icons/`, and keep the `site/index.html` mod strip in sync. Local source: `C:\Users\magni\Documents\catosaur-xyz-website`.
- [ ] Update this plan's Status line with the released version and test evidence.
- [ ] **Verify:** a fresh Gale profile installs the release ZIP and loads it with no errors; the catosaur.xyz catalogue shows the mod with its icon.

## 10. Open tuning points

- **Flight duration default (300 s):** tune in playtests after Phase 1. Owner: the user.
- **Inbox size (16 slots) and outbox size (8 stacks):** tune after first playtest.
- **Leveling XP values and carry-weight threshold:** Phase 3; tune with real playtest data.
- **Mailbox capacity:** not yet set; pick a value in Phase 3.
- **Crafting recipe and feat/station gating:** not yet decided; pick in Phase 3 with the owner.
- **Destroyed-coop rule:** the Section 5 default is a proposal; confirm in Phase 2.
- **Equipped slot for the leveling XP stream:** Valheim has no shoulder slot; choose in Phase 3.
