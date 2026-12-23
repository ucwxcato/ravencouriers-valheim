# Changelog

## 0.2.0

- Write and mail multi-page books (up to 20 pages) with title, bind action, and author name.
- Build a Wall Parchment from the hammer (1 wood, 1 feathers, 1 resin). Pin notices on walls, copy a sealed letter onto it, and lock it with your wax seal. Any player can read; writing needs build access.
- Pick a wax color and emblem before sealing a letter.
- Glowing rune on a coop while unread mail waits inside.
- Raven take-off, arrival, and return sounds (mute with `Audio.EnableCourierSounds`).
- Live flight countdown and delivery history in the coop panel.
- New settings: `Coop.EnableUnreadRune`, `Coop.HistoryMaxEntries`, `Audio.EnableCourierSounds`, `Items.RequireBoundBookToSend`.

## 0.1.0

First public release.

- Build one raven coop per character for 10 wood. Its raven uses Hugin's model and waits on the roof.
- Write, sign, and seal letters on parchment with the Arabella handwriting font. Craft a letter in the inventory with 1 wood and 1 feather.
- Address mail to any character who has joined the world. Each flight carries one item unit.
- Deliver to a recipient's coop, directly to an online character without a coop, or silently to an offline character's coop.
- Includes server-side send checks, per-character-pair cooldowns, persistent flights, delivery receipts, and return-to-outbox handling.
- Configurable outbound time, return time, inbox size, and cooldown.