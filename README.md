# RavenCouriers

![RavenCouriers: by raven, across the lands](https://raw.githubusercontent.com/ucwxcato/ravencouriers-valheim/main/src/RavenCouriers/Assets/images/letter2.png)

A wax seal, a written word, and wings to carry them.

RavenCouriers lets you send letters, bound books, and single item units to other characters in your Valheim world. Build a coop, and its raven will carry your mail to the recipient's coop. If the recipient is online and has no coop, the raven will bring it straight to them.

Seal your letters with wax colors and emblems of your choosing. Write or mail multi-page books bound with your character name. Pin writable parchment notices flat on walls for any traveler to read. A glowing rune wakes on a coop while unread mail waits inside. Your coop shows how long the raven will be away and keeps a ledger of past deliveries. Hear the raven's wings at take-off, arrival, and return.

RavenCouriers is based on [Ravencrest Couriers](https://thraxerrrr.github.io/RavencrestCouriers/), a courier mod for **Conan Exiles**. This is the Valheim adaptation of that idea, with its own code and assets.

## Before you play

Install these through Gale, r2modman, or another Thunderstore-compatible mod manager:

- BepInExPack Valheim
- Jötunn
- RavenCouriers

RavenCouriers is required on the server and on every client. For a dedicated server, use the same mod version everywhere.

## Build the roost

Open the hammer and find **Raven Coop** in the RavenCouriers category. It costs **10 wood**.

Use the coop to open its panel. Your raven should be home on the roof, ready for its first delivery.

Each character can keep one coop. If you try to place another, the game stops you. If the server finds an extra coop, it removes it, drops its contents, and refunds 10 wood.

![RavenCouriers raven in the world](https://raw.githubusercontent.com/ucwxcato/ravencouriers-valheim/main/src/RavenCouriers/Assets/images/raven1.png)

## Write and seal a letter

Craft a **Letter** in your inventory with **1 wood and 1 feather**. No crafting station is needed.

Right-click the letter to unroll the courier scroll.

Write up to **2,000 characters**, pick your **Wax** color and **Mark** emblem, then choose **Seal letter**. Sealing adds your character's name and makes the letter read-only. It cannot be undone, so finish writing before you seal.

![The Letter item and its description](https://raw.githubusercontent.com/ucwxcato/ravencouriers-valheim/main/src/RavenCouriers/Assets/images/letter-ingame.png)

Sealed letters are read-only. An unsealed draft cannot be placed in the outbox.

## Write and bind a book

Craft a **Book** in your inventory with **2 leather scraps, 2 wood, and 1 resin**. No crafting station is needed.

Right-click the book to open the leather-bound tome. You can title your book, write up to **20 pages** (1,200 characters per page), turn spreads with the tray buttons or arrow keys, and choose **Bind book** to sign and lock it for raven delivery.

![Open leather-bound book editor](https://raw.githubusercontent.com/ucwxcato/ravencouriers-valheim/main/src/RavenCouriers/Assets/images/book1.png)

## Pin a writable parchment to a wall

Open the hammer and choose **Wall Parchment** in the RavenCouriers category. It costs **1 wood, 1 feathers, and 1 resin**. It mounts flat on wood or stone walls, like a sign.

Hover shows the notice title or first line, or **Blank Parchment** when empty. Press **E** to read or write up to **2,000 characters**.

- Any player can read a posted parchment.
- Writing, copying, and locking need build access. A ward blocks players who may not edit there.
- **Copy letter** stamps the text and wax seal from a sealed Letter in your inventory onto the parchment.
- **Lock notice** signs your character name and shows your wax seal. Locked notices are read-only for everyone. Players with build access can choose **Unlock notice** to correct a mistake.

The text, signer, and wax seal save with the world and stay after save, quit, and reload.

![Wall Parchment notice scroll](https://raw.githubusercontent.com/ucwxcato/ravencouriers-valheim/main/src/RavenCouriers/Assets/images/wall-parchment.png)

## Send the raven

1. Open your coop.
2. In **Your items**, click the item you want to send. Exactly one unit moves to the outbox. If it is a stack, the rest stays with you.
3. Choose a character under **Recipient**.
4. Press **Send one**.

The first occupied outbox slot is the one sent. Click an item in the outbox before sending if you want to take it back.

The recipient list shows characters who have joined this world, with their online status and delivery route. Another character on the same account is a separate, valid recipient. Your active character cannot send to itself.

![RavenCouriers raven ready for delivery](https://raw.githubusercontent.com/ucwxcato/ravencouriers-valheim/main/src/RavenCouriers/Assets/images/raven2.png)

Your raven leaves the roof when the flight begins. It must return before that coop can send again. A successful send also starts a **90-second cooldown for that sender and recipient pair**. You can still send to a different character during that time.

## Where the mail lands

| Recipient | Delivery |
| --- | --- |
| Online and has a coop | The raven flies to the coop. The item goes into its inbox, and the recipient sees an arrival effect and **You received a letter in the mail.** |
| Online without a coop | The raven flies to the character. The item goes into their inventory, with an arrival effect and **A raven delivered a letter to you.** |
| Offline and has a coop | The item is delivered silently to the coop inbox and waits there for the recipient's next visit. |
| Offline without a coop | The send is refused before launch. The item stays in your outbox. |

Delivery works across the world. There is no distance limit and no cross-server delivery.

![RavenCouriers delivery in Valheim](https://raw.githubusercontent.com/ucwxcato/ravencouriers-valheim/main/src/RavenCouriers/Assets/images/raven3.png)

## When the raven cannot deliver

The raven brings the item home instead of deleting it. This can happen when the recipient's inbox is full, the destination coop is gone, or an online recipient has no room in their inventory. The item returns to your outbox, and the status line tells you why.

If the outbox is full when the raven returns, make room and it will try again.

Common send refusals:

| Message or problem | What to do |
| --- | --- |
| **Seal the letter before sending it.** | Open the draft, finish writing, and seal it. |
| **This coop's raven is already flying.** | Wait for the raven to return to the roof. |
| **That recipient is on cooldown.** | Wait for that sender-recipient cooldown to end, or choose someone else. |
| **The character is offline and has no raven box.** | Wait until they are online, or ask them to build a coop. |
| **No other characters known** | Another character must join the world once before you can address mail to them. |
| **You cannot send mail to the same character.** | Choose another character. A different character on the same account is allowed. |

## Server settings

Settings are in `BepInEx/config/com.vhouseholds.ravencouriers.cfg`. Flight and cooldown settings are server-controlled.

| Setting | Default | What it controls |
| --- | ---: | --- |
| `Flight.SecondsToRecipient` | 10 | Seconds for the outbound flight. |
| `Flight.SecondsToReturn` | 10 | Seconds for the raven to fly home after delivery. |
| `Flight.DeliveryCheckSeconds` | 1 | How often the server checks arrivals and returns. |
| `Coop.InboxSlots` | 16 | Inbox slots per coop. Restart after changing it. |
| `Coop.SendCooldownSeconds` | 90 | Cooldown for each sender-recipient character pair. |
| `Coop.EnableUnreadRune` | true | Show the glowing rune on a coop while unread mail waits inside. |
| `Coop.HistoryMaxEntries` | 20 | How many recent deliveries the coop panel shows. |
| `Audio.EnableCourierSounds` | true | Play raven take-off, arrival, and return sounds on your client. |
| `Items.RequireBoundBookToSend` | true | Require a book to be bound before a raven can carry it. |

`SecondsToRecipient` and `SecondsToReturn` can be set independently from 1 to 86,400 seconds. `DeliveryCheckSeconds` accepts 1 to 60 seconds. `InboxSlots` accepts 4 to 32 slots. `SendCooldownSeconds` accepts 0 to 3,600 seconds.

## Credits

- **Original concept:** [Ravencrest Couriers](https://thraxerrrr.github.io/RavencrestCouriers/), a courier mod for Conan Exiles. RavenCouriers is the Valheim adaptation, with separate code and assets.
- **Bird house model:** [Bird house](https://sketchfab.com/3d-models/bird-house-677ba8fe57cc4dc9aeab95b19eff7d18) by [moonomori](https://sketchfab.com/moonomori), licensed as **CC Attribution** on the model page. The model is unchanged and is scaled in game.
- **Wall parchment model (0.2.0):** [Blender Burning Parchment And Procedural Flame](https://sketchfab.com/3d-models/blender-burning-parchment-and-procedural-flame-3b931cc669964e49a246ac958e49c23b) by [pizzabrian](https://sketchfab.com/pizzabrian), licensed under [CC-BY-4.0](http://creativecommons.org/licenses/by/4.0/). Flame and smoke nodes were removed, leaving only the `Parchment_2` scroll, which was baked double-sided, scaled, and rotated for flat wall mounting.
- **Arabella font:** Dieter Steffmann, under the 1001Fonts Free For Commercial Use License. The EULA is included beside the plugin as `Arabella-EULA.txt`.
- **Raven:** Hugin's model and animator from Valheim are used at runtime. No Valheim model files are included in this package.
- **Framework:** BepInEx and Jötunn.