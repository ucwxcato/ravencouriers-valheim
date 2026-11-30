using System;

namespace RavenCouriers.Coop
{
    // Slot layout of the coop's one Container. Pure, so it can be unit-tested without the game.
    // Slots are numbered row by row from the top left: index = x + y * ColumnCount.
    //
    // Sections, in order: outbox (items waiting to send), nest (the raven), inbox (delivered items),
    // in flight (items on the way). The inbox size comes from config; everything else is fixed.
    public static class CoopLayout
    {
        public const int ColumnCount = 8;
        public const int RowCount = 7;
        public const int TotalSlots = ColumnCount * RowCount;

        public const int OutboxSlots = 8;
        public const int NestSlots = 1;
        public const int FlightSlots = 8;
        public const int MinInboxSlots = 4;
        public const int MaxInboxSlots = 32;

        public static SlotRange Outbox => new SlotRange(0, OutboxSlots);

        public static SlotRange Nest => new SlotRange(OutboxSlots, NestSlots);

        public static SlotRange Inbox(int inboxSlots)
        {
            ValidateInbox(inboxSlots);
            return new SlotRange(OutboxSlots + NestSlots, inboxSlots);
        }

        public static SlotRange Flight(int inboxSlots)
        {
            ValidateInbox(inboxSlots);
            return new SlotRange(OutboxSlots + NestSlots + inboxSlots, FlightSlots);
        }

        public static int IndexOf(int x, int y) => x + y * ColumnCount;

        private static void ValidateInbox(int inboxSlots)
        {
            if (inboxSlots < MinInboxSlots || inboxSlots > MaxInboxSlots)
            {
                throw new ArgumentOutOfRangeException(nameof(inboxSlots),
                    $"Inbox slots must be between {MinInboxSlots} and {MaxInboxSlots}.");
            }
        }
    }

    public readonly struct SlotRange
    {
        public SlotRange(int start, int count)
        {
            Start = start;
            Count = count;
        }

        public int Start { get; }
        public int Count { get; }

        // Exclusive end index.
        public int End => Start + Count;

        public bool Contains(int index) => index >= Start && index < End;
    }
}
