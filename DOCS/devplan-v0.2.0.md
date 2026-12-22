# RavenCouriers 0.2.0 — Feature Expansion Development Plan

> **Status:** Planned (authored 2026-12-22). Zero implementation source exists for 0.2.0 features; 0.1.0 is released on Thunderstore and verified in single-player for the base coop, letter, and flight loop.
>
> **Purpose:** Expand RavenCouriers after 0.1.0 with six player-facing improvements: glowing unread-mail coop runes, raven launch/arrival audio, live flight countdowns and delivery history, customizable wax seals, flat wall-mounted parchment notices (`RC_WallParchment`), and multi-page books (`RC_Book`).
>
> **Authority:** This document owns the design, schemas, asset contracts, and verification gates for the 0.2.0 expansion. Canonical plugin architecture, 0.1.0 invariants, and existing flight/registry contracts remain owned by [DOCS/devplan.md](devplan.md).
>
> **Target:** Valheim 1.0.31 (network version 42), BepInEx 5.4.23.6, Jötunn 2.30.3.0, **netstandard2.1**, deployed to `C:\Users\magni\AppData\Roaming\com.kesomannen.gale\valheim\profiles\Raven Couriers test profile`.

---

## 0. Outcome

Players returning to base immediately see a glowing rune on their coop when mail awaits, hear Hugin-style raven caws and wing flaps on take-off and delivery, watch live arrival/return timers and a recent mail log inside the coop panel, stamp letters with chosen wax colors and emblems, pin readable parchment notices flat onto walls, and write or mail multi-page bound books.

Complete when:

```text
player builds RC_Coop or crafts RC_Letter / RC_Book / RC_WallParchment
  -> seals a letter with a chosen wax color and emblem
  -> sends it via coop -> Hugin launch audio plays; CoopPanel shows live countdown and updates delivery history
  -> recipient coop displays a glowing rune while inbox has >= 1 item; arrival plays audio + visual pulse
  -> player crafts and writes a multi-page RC_Book, sends it by raven, and reads/turns pages after delivery
  -> player places RC_WallParchment flat on a wall, writes or copies a notice onto it, and any player can read it
  -> all custom data and ZDO state survive world save/quit/reload and server restart without item loss
```

---

## 1. Locked decisions

- **Backward-compatible 0.1.0 item data.** Existing `RC_Letter` items (`rc_letter_text`, `rc_letter_sealed`, `rc_letter_signer`) continue to load cleanly. Missing seal color/emblem keys default to Crimson (`crimson`) and the `RC` monogram (`rc`).
- **One native coop Container remains untouched.** `CoopLayout` slot ranges (`Outbox`, `Nest`, `Inbox`, `Flight`) and `Container` persistence stay exactly as in `DOCS/devplan.md`. The unread rune, flight countdown, and delivery history read from ZDO/server state without altering container slot layout.
- **No per-frame network sync for countdowns.** `CoopPanel` computes remaining outbound/return seconds locally from `DepartedAt`, `OutboundDuration`, `ReturnDuration`, and `ZNet.instance.GetTimeSeconds()`, synced only on launch, arrival, return, and panel open.
- **Server-owned delivery history.** Delivery history is recorded on the server in `FlightService` / a dedicated log store under `BepInEx/config/RavenCouriers/`, never trusted from clients, and sent over `ZRoutedRpc` when a player opens their coop.
- **Client-only audio playback.** Sound effects never run on dedicated servers (`ZNet.instance.IsDedicated()` guard). Audio uses Hugin's existing `EffectList` clips when `global::Raven.m_instance` is loaded, with safe AudioSource fallback so missing Hugin never errors or blocks delivery.
- **Wall parchment asset stripping and attribution (`2026-12-22`).** `assets/glbs/parchment-onto-wall/parchment1-wall.glb` contains Sketchfab `Procedural Flame_0`, `Parchment Flame*`, and `Smoke_*` nodes alongside `Parchment_2` (`Object_8`, mesh 3). Only `Parchment_2` is used for `RC_WallParchment`; all flame and smoke meshes/materials must be stripped before runtime rendering. Because the embedded `asset.extras` record license `CC-BY-4.0` by `pizzabrian` (`https://sketchfab.com/pizzabrian`), release credits in `README.md` and `catosaur.xyz` must attribute the model and note that flame/smoke nodes were removed and orientation was adjusted for wall mounting.
- **Wall parchment base and permissions.** `RC_WallParchment` clones Valheim's `sign` piece for native flat wall placement and rotation, strips the vanilla `Sign` script and wood mesh, converts the `Parchment` material to Valheim's `Custom/Piece` shader (matching `BirdHouseVisual.cs`), allows any player to read on `Interact`, and enforces `PrivateArea.CheckAccess` before editing or locking.
- **Multi-page books are single-unit courier cargo.** `RC_Book` is non-stackable (`StackSize = 1`) and fits inside `Outbox`, `Inbox`, `Flight`, and `Direct` delivery as one item unit through the existing `FlightService` path.
- **Book icon and world-drop artwork (`2026-12-22`).** `RC_Book` embeds `src/RavenCouriers/Assets/Icons/book1.png` (768×768 RGBA transparent PNG) as `RavenCouriers.Book1.png` in `RavenCouriers.csproj` and uses it for both its inventory icon and its world-drop visual (`ApplyWorldVisual`, following `LetterItem.cs`).

---

## 2. Goals and non-goals

### Goals

- Glowing emissive rune indicator + unread count on `RC_Coop` when inbox slots are non-empty.
- Take-off, delivery/arrival, and return sound effects triggered via existing flight/notice hooks.
- Live `Arriving in Xs` / `Returning in Xs` display in `CoopPanel` plus a persistent recent delivery history list (sent & received).
- Wax seal color palette and emblem picker in `LetterEditor` prior to sealing.
- Buildable flat wall parchment (`RC_WallParchment`) using the cleaned `Parchment_2` mesh from `parchment1-wall.glb`, with ZDO-persisted text, optional seal/signature display, and optional "copy from held/inventory sealed letter" or direct writing.
- Craftable multi-page `RC_Book` with paged Arabella editor/reader, title, author, lock/bind action, and raven delivery support.

### Explicitly out of scope

- Rich text / embedded images inside letters, books, or wall parchments (`TMP` keeps `richText = false` to avoid markup injection and broken caret math).
- Multiple unread indicators per item type or floating minimap pins (minimap tracking remains Phase 3 in `DOCS/devplan.md`).
- Bookcases or lectern furniture pieces.
- Custom voice acting or external `.wav`/`.ogg` audio packs bundled unless Hugin's built-in clips prove insufficient.
- Changing 0.1.0 single-unit flight rules or adding multi-item parcel bundling.

---

## 3. User experience / operational flow

### A. Unread mail rune & audio feedback

1. When `FlightService` delivers an item into a coop's `Inbox` (or removes the last item when the owner retrieves mail), the coop's ZDO `rc_unread_count` updates.
2. `RavenCoop` observes `rc_unread_count > 0` on clients: a subtle glowing runestone sigil mesh/decal and warm point light activate above the coop entrance, and hovering displays `Raven Coop (Unread: N)`.
3. When a flight launches (`OnFlightVisual`), Hugin's take-off flap/caw plays at the source coop. When a box or direct delivery arrives (`OnDeliveryNotice` / `OnDirectDelivery`), an arrival chime/caw plays at the destination. When the raven lands back on the roof, a soft landing flap plays if within audible range.

### B. Live flight countdown & delivery history

1. Player opens `CoopPanel` while a raven is away.
2. `CoopPanel` receives the active flight summary (`DepartedAt`, `OutboundDuration`, `ReturnDuration`, `Status`, `RecipientName`, `ItemName`) and recent history rows via RPC.
3. The **In flight** area ticks once per second while open: `To Gobbo: arriving in 6s` -> `Returning home: 9s` -> `Home on the coop`.
4. A **History** tab/sub-view (or toggleable list replacing the right-hand inbox/outbox view cleanly without cramming the 960×900 wood panel) shows up to 20 recent entries: `[Sent] Letter -> Gobbo (Delivered)` or `[Received] Iron <- Ulfr`.

### C. Custom wax seals

1. Player opens an unsealed `RC_Letter` in `LetterEditor`.
2. Above or beside the **Seal letter** button, two compact selector controls cycle or pick **Wax color** (Crimson, Pine, Gold, Charcoal, Cobalt) and **Emblem** (RC, Raven, Shield, Rune, Crown).
3. A live preview shows the tinted ragged wax disc and emblem before confirming.
4. Clicking **Seal letter** -> **Confirm seal** locks `rc_letter_sealed = "1"`, `rc_letter_signer`, `rc_letter_seal_color`, and `rc_letter_seal_emblem` onto `ItemData.m_customData`. All readers (sender, recipient, wall copy) see that exact wax seal.

### D. Placeable wall parchment (`RC_WallParchment`)

1. Player selects **Wall Parchment** in the Hammer (`RavenCouriers` category) and aims at a wall; `sign`-derived placement snaps it flat against the wall face.
2. Any player looking at it sees its title/first line (or `"Blank Parchment"`) in hover text and `[E] Read` (or `[E] Write` if editable and permitted by ward).
3. Pressing `E` opens `LetterEditor` (or shared parchment viewer/editor) bound to the piece's ZDO.
4. Players with build access can write text, optionally paste/stamp from an inventory `RC_Letter`, or lock/sign it so passersby can read without overwriting.

### E. Multi-page books (`RC_Book`)

1. Player crafts `RC_Book` in their inventory (or workbench, see Section 10).
2. Right-clicking `RC_Book` opens `BookEditor`: editable title line at the top, Arabella body area for the current page, `< Previous` / `Page X of Y` / `Next >` controls, `+ Page` (up to `MaxBookPages`), and **Bind book** (optional one-way lock recording the author's character name, analogous to sealing a letter).
3. `RC_Book` can be placed in the `RC_Coop` outbox and sent by raven to any valid recipient. An unbound draft book may either be sent editable or require binding first (locked as: **require binding before sending**, matching sealed-letter integrity, tunable via config `RequireBoundBookToSend = true`).

---

## 4. Architecture and ownership

### Proposed additions to `src/RavenCouriers/`

```text
src/RavenCouriers/
  RavenCouriers.csproj               (embed Assets/Icons/book1.png as RavenCouriers.Book1.png + ravencouriers_parchment)
  Assets/
    Icons/book1.png                  (present: 768x768 RGBA book icon + world-drop texture)
    SealEmblems/                     (optional 64x64 monochrome emblem masks if procedural glyphs are not used)
  Bundles/
    ravencouriers_parchment          (AssetBundle built from stripped Parchment_2 + 256x256 icon, when Unity builds)
  Coop/
    CoopRuneIndicator.cs             (emissive rune quad/mesh + light toggled by rc_unread_count)
    CoopPanel.cs                     (extended: live countdown timer, History toggle view)
    CoopHoverNamePatch / CoopInteraction.cs (unread count in hover text, unread ZDO sync on close/take)
    RavenCoop.cs                     (manages CoopRuneIndicator + landing SFX transition)
  Flight/
    FlightHistoryStore.cs            (server-side per-world history persistence & per-player query)
    FlightService.cs                 (records Sent/Delivered/Returned events; broadcasts active flight timing)
    RavenAudio.cs                    (client-only Hugin EffectList + procedural fallback SFX helper)
    RavenVisual.cs                   (triggers launch SFX on spawn, return landing SFX on completion)
    ArrivalEffect.cs                 (plays arrival SFX alongside light + motes)
  Items/
    WaxSealCatalog.cs                (pure data: color table, emblem table, legacy defaults; unit-testable)
    LetterItem.cs                    (seal color & emblem customData helpers)
    LetterEditor.cs                  (wax color + emblem picker UI before sealing)
    BookItem.cs                      (RC_Book CustomItem, multi-page m_customData serializer, size guards)
    BookEditor.cs                    (paged Jötunn wood + parchment reader/editor sharing Arabella loader)
    ParchmentFontProvider.cs         (shared Arabella TMP_FontAsset + paper/seal sprite cache extracted from LetterEditor)
  Pieces/
    ParchmentVisual.cs               (loads ravencouriers_parchment bundle or stripped GLB visual; applies Custom/Piece)
    WallParchmentPiece.cs            (registers RC_WallParchment cloned from sign)
    WallParchment.cs                 (ZDO-backed Interact/Hoverable/PrivateArea piece opening LetterEditor in ZDO mode)
  Net/
    RavenNetwork.cs                  (adds RC_RequestCoopStatus / RC_CoopStatus for live countdown + history rows)
tests/RavenCouriers.Tests/
  WaxSealCatalogTests.cs             (legacy fallback, valid IDs, color/emblem lookup)
  BookDataTests.cs                   (pure page packing/unpacking, char/page clamping, m_customData round-trip)
  FlightHistoryTests.cs              (ring-buffer cap, serialization, escaping)
```

### Unity project additions (`unity/RavenCouriers-Valheim/`)

- `Assets/RavenCouriers/WallParchment/parchment1-wall.glb` (source import)
- `Assets/Editor/WallParchmentBuilder.cs`: imports `parchment1-wall.glb`, instantiates only `Parchment_2` (dropping `Procedural Flame_0`, `Parchment Flame*`, `Smoke_*`), rotates `Parchment_2` upright onto the X-Y wall plane with back at `Z = 0` facing `-Z`/`+Z` to match `sign`, scales to ~`0.70 m` tall, renders `RC_WallParchment_Icon.png`, and builds bundle `ravencouriers_parchment`.

### Ownership boundary

- **Server owns:** `rc_unread_count` for offscreen/online box deliveries, `FlightHistoryStore`, and `CoopStatus` responses.
- **Client owns:** `CoopRuneIndicator` rendering, `RavenAudio` playback, live 1-second `CoopPanel` countdown interpolation, and UI rendering for `LetterEditor` / `BookEditor` / `WallParchment`.
- **Shared pure C# (`WaxSealCatalog`, `BookDocument`, `FlightHistoryEntry`)** contains zero Unity types so xUnit tests verify parsing, caps, and backward compatibility without the game running.

---

## 5. Data, lifecycle, and failure handling

### Custom data & ZDO schemas

1. **Wax Seal (`RC_Letter` `m_customData`)**
   - `rc_letter_seal_color`: string ID (`crimson` | `pine` | `gold` | `charcoal` | `cobalt`). Default if absent/unknown: `crimson`.
   - `rc_letter_seal_emblem`: string ID (`rc` | `raven` | `shield` | `rune` | `crown`). Default if absent/unknown: `rc`.

2. **Multi-Page Book (`RC_Book` `m_customData`)**
   - `rc_book_title`: max 64 chars.
   - `rc_book_author`: signer character name when bound.
   - `rc_book_bound`: `"1"` when locked/bound, `"0"` or absent while draft.
   - `rc_book_pages`: integer string `1..20`.
   - `rc_book_p_0` .. `rc_book_p_19`: page body, each capped at `1200` chars (total worst-case book text `~24 KB`, well inside Valheim `ZPackage`/ZDO limits).
   - **Rule:** If `rc_book_pages` is corrupted or out of range on load, clamp safely to `1..MaxPages` without throwing or dropping the item.

3. **Wall Parchment (`RC_WallParchment` ZDO keys)**
   - `rc_wp_text`: UTF-8 string capped at `2000` chars.
   - `rc_wp_title`: optional header capped at `48` chars (defaults to `"Parchment"`).
   - `rc_wp_signer`: character name if signed/locked.
   - `rc_wp_locked`: `bool` (`false` = editable by anyone with ward/build access; `true` = read-only for everyone, except creator can unlock or break piece with hammer. **Decision:** creator can unlock, so base signs aren't bricked if a typo is spotted).
   - `rc_wp_seal_color`, `rc_wp_seal_emblem`: optional wax seal displayed when signed/locked.

4. **Coop Unread Rune (`RC_Coop` ZDO key)**
   - `rc_unread_count`: `int`. Updated server-side whenever `FlightService` puts an item into `CoopLayout.Inbox` and synced client-side when `CoopPanel` takes items from the inbox (with server validation/recompute on `CoopInteract` / `CoopOwnership` tick so unloaded-then-loaded coops never stay desynced).

5. **Delivery History (`BepInEx/config/RavenCouriers/history-<worldUid>.txt`)**
   - Pipe-delimited UTF-8 with Base64-encoded strings (matching `KnownPlayerRegistry` and `FlightService` save format) and overwrite-safe `File.Copy` temp-file write.
   - Records: `TimestampUtcTicks | SenderId | SenderName | RecipientId | RecipientName | ItemName | Status (Delivered/Returned/Failed) | Mode (Box/Direct) | Reason`.
   - Capped at `MaxHistoryPerCharacter = 30` (or `MaxWorldHistory = 500`, trimmed on save) so the file cannot grow unbounded on long-lived servers.

### Concurrency & failure handling

- **Direct delivery audio:** Only play delivery audio on `RC_DirectDelivery` when `TryReceiveDirect` newly accepts the item (not on deduplicated retries), preventing double-caws.
- **Wall parchment concurrent edits:** Because `ZDO` writes use Valheim's owner-claim pattern (`m_nview.ClaimOwnership()` before `Set`), claim ownership before saving wall parchment text; if another player is concurrently editing, the latest owner commit wins cleanly without corrupting ZDO.
- **AssetBundle missing/unavailable fallback for `RC_WallParchment`:** Keep `WallParchmentPiece` gated clearly on `ParchmentVisual.LoadVisualPrefab()`. If Unity AssetBundle build is blocked by missing Unity license on this machine, log a clear error and fail safely without registering a broken invisible/flaming piece (or evaluate runtime glTF import only if explicitly approved later; AssetBundle matching `BirdHouseVisual.cs` is the locked primary path).

---

## 6. Configuration, permissions, and integrations

### New config keys (`Plugin.cs` / `com.vhouseholds.ravencouriers.cfg`)

```ini
[Audio]
# Client-side toggle so players sensitive to bird sounds can mute courier SFX locally.
EnableCourierSounds = true

[Coop]
# Show the glowing unread rune on coops with items in their inbox.
EnableUnreadRune = true
# Max history entries returned per character when opening a coop panel.
HistoryMaxEntries = 20

[Items]
# Require RC_Book to be bound/signed before a raven can carry it.
RequireBoundBookToSend = true
```

### Permissions

- `RC_WallParchment`: Reading (`Interact`) is public; writing/editing/locking requires `PrivateArea.CheckAccess(transform.position)`. Breaking requires normal Valheim hammer + ward permission.
- `FlightHistoryStore`: A character's coop panel only receives history entries where `SenderId == requesterId || RecipientId == requesterId`. Players cannot read other players' private delivery logs.

---

## 7. Safety, security, and product constraints

- **Text sanitization:** All `TextMeshPro` surfaces keep `richText = false` (`LetterEditor`, `BookEditor`, `WallParchment`) and clamp lengths before writing to `m_customData` or `ZDO` (`2000` chars letter/wall, `1200` chars × `20` pages max book).
- **No flame/smoke leakage from `parchment1-wall.glb`:** The AssetBundle builder must instantiate *only* `Parchment_2` (and verify zero `Flame`/`Smoke` renderers remain), avoiding bright unlit/alpha artifacts on Valheim walls.
- **CC-BY-4.0 compliance:** Ship attribution for `parchment1-wall.glb` (`pizzabrian`, Sketchfab link, `CC-BY-4.0`, and explicit list of modifications: flame/smoke removed, rotated & scaled for wall mounting, converted to `Custom/Piece`) in `README.md` before any 0.2.0 upload.

---

## 8. Verification matrix

| Scenario | Expected result | Evidence required |
|---|---|---|
| Box delivery while recipient online/offline | `rc_unread_count` increments; glowing rune + light appear on recipient coop; hover shows unread count; taking last item extinguishes rune | Two-client test + screenshot of glowing rune on coop |
| Take-off, arrival, return audio | Flap/caw plays on launch at sender coop, arrival at box/player, and return; zero errors on dedicated server or when Hugin is absent | Runtime log + audio smoke test; mute config toggle check |
| Live flight countdown | Opening coop mid-flight counts down outbound seconds then return seconds accurately against `SecondsToRecipient` / `SecondsToReturn` | In-game observation at 10s/10s and asymmetric 10s/20s config |
| Delivery history persistence | Sent, delivered, and returned flights appear in sender/recipient History view, survive server restart, and hide third-party mail | Two-client test + server restart check + `history-*.txt` inspection |
| Custom wax seals | Selecting color + emblem previews correctly, persists in `m_customData`, locks on seal, and displays identically to recipient; 0.1.0 letters render Crimson + RC | Unit test (`WaxSealCatalogTests`) + two-client screenshot |
| `RC_WallParchment` placement & text | Snaps flat onto exterior/interior walls with no flames/smoke, uses `Custom/Piece` lighting, readable by non-owners, ward blocks unauthorized edits, text survives save/reload | In-game placement screenshot + save/reload + two-client ward test |
| `RC_Book` craft, multi-page edit, bind, and send | Crafts with `book1.png` icon, drops in world with `book1.png` visual, adds/edits/navigates multiple pages, binds with author signature, flies via `RC_Coop` to recipient, and preserves all pages after reload | Unit test (`BookDataTests`) + inventory/drop screenshot + two-client send + save/reload check |

---

## 9. Phased checklist

### Phase 0 — Prerequisites & AssetBundle gate

- [ ] Resolve Unity 6000.0.75f1 license/editor access on this machine (or approved alternative pipeline) to build `ravencouriers_parchment` from `assets/glbs/parchment-onto-wall/parchment1-wall.glb`.
- [ ] Write `Assets/Editor/WallParchmentBuilder.cs` to extract only `Parchment_2`, orient it flat on the wall plane with origin at the back face center, generate `RC_WallParchment_Icon.png`, and verify zero `Flame`/`Smoke` meshes or materials exist in the resulting prefab.
- [ ] Extract `ParchmentFontProvider.cs` so `LetterEditor`, `BookEditor`, and `WallParchment` share one `Arabella` `TMP_FontAsset`, paper sprite, and wax seal generator.
- [ ] **Verify:** `ravencouriers_parchment` AssetBundle builds with `Parchment_2` only and embeds cleanly in `RavenCouriers.csproj`.

### Phase 1 — Coop feedback & wax seals (low-risk QoL bundle)

- [ ] Implement `WaxSealCatalog.cs`, update `LetterItem.cs` and `LetterEditor.cs` with wax color & emblem selection + preview, and add `WaxSealCatalogTests.cs`.
- [ ] Implement `CoopRuneIndicator.cs` + `rc_unread_count` ZDO sync in `FlightService.cs`, `CoopPanel.cs`, and `CoopInteraction.cs`.
- [ ] Implement `RavenAudio.cs` (client-only Hugin `EffectList` + fallback) wired to launch, arrival, and return events, gated by `Audio.EnableCourierSounds`.
- [ ] Add live `In flight` countdown and `FlightHistoryStore.cs` + `CoopPanel` History toggle + `FlightHistoryTests.cs`.
- [ ] **Verify:** `dotnet test` passes new + existing unit tests; single-player & two-client smoke tests confirm rune toggle, audio cues, live countdown, history persistence across restart, and custom wax seals on both sender and recipient clients.

### Phase 2 — Multi-page books (`RC_Book`)

- [ ] Embed `src/RavenCouriers/Assets/Icons/book1.png` in `RavenCouriers.csproj` (`LogicalName="RavenCouriers.Book1.png"`) and implement `BookItem.cs` (`RC_Book` registration, inventory icon and world-drop visual from `book1.png`, inventory/workbench recipe, multi-page `m_customData` pack/unpack with length/page caps) plus `BookDataTests.cs`.
- [ ] Implement `BookEditor.cs` (title, Arabella pages, `<` / `>` navigation, add/delete page, Bind book confirmation, read-only locked/container viewing).
- [ ] Ensure `FlightService.cs` and `CoopPanel.cs` handle `RC_Book` bound check (`RequireBoundBookToSend`), one-unit transfers, and delivery receipts identically to `RC_Letter`.
- [ ] **Verify:** `BookDataTests` pass; two-client test sends a 5-page bound book via coop and confirms all pages survive reload and drop/pickup.

### Phase 3 — Placeable wall parchment (`RC_WallParchment`)

- [ ] Implement `ParchmentVisual.cs` converting `Parchment` glTF material to `Custom/Piece` (matching `BirdHouseVisual.cs` settings).
- [ ] Implement `WallParchmentPiece.cs` (cloned from `sign`, Hammer `RavenCouriers` category) and `WallParchment.cs` (`Hoverable`, `Interactable`, `PrivateArea.CheckAccess`, ZDO persistence, optional stamp/copy from sealed `RC_Letter`).
- [ ] Wire `LetterEditor` (or shared viewer mode) to edit/read ZDO-backed wall parchments cleanly with Escape close.
- [ ] **Verify:** Wall placement sits flush against wood and stone walls without z-fighting or floating gaps; non-owners can read but cannot edit inside a ward; text and optional wax seal survive save/quit/reload.

### Phase 4 — 0.2.0 release packaging

- [ ] Update `README.md` with new features, wall parchment recipe/placement, book crafting, wax seals, new config keys, and `pizzabrian` CC-BY-4.0 credit.
- [ ] Bump `Plugin.Version`, `RavenCouriers.csproj` `<Version>`, `Thunderstore/manifest.json`, and `Thunderstore/CHANGELOG.md` to `0.2.0`.
- [ ] Run `.\build-thunderstore.ps1 -CheckImageUrls` and verify the release zip in a clean Gale profile before uploading.
- [ ] **Verify:** Clean profile load with zero errors in `LogOutput.log`; Thunderstore zip verified.

---

## 10. Open tuning points

- **Wall parchment recipe:** Proposed `1 Wood + 1 Feathers + 1 Resin` (or `1 Wood + 1 Feathers` matching `RC_Letter`); confirm crafting station (`None` vs `piece_workbench`) before Phase 3.
- **Book recipe and page limits:** Proposed `2 LeatherScraps + 2 Wood + 1 Resin`, `MaxBookPages = 20`, `MaxCharsPerPage = 1200`; tune after playtesting TMP layout fit.
- **Wall parchment lock rule:** Proposed creator/ward-permitted unlockable toggle so typos on town notice boards can be corrected without dismantling the piece; confirm whether one-way permanent seal is preferred instead.
- **Audio source when Hugin has despawned:** Decide whether to cache Hugin's `AudioClip` references at first world spawn so coop sounds still play even if Hugin has not visited the current session yet.
