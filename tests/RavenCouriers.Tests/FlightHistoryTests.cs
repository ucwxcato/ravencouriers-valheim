using System;
using RavenCouriers.Flight;
using Xunit;

namespace RavenCouriers.Tests
{
    public sealed class FlightHistoryTests
    {
        [Fact]
        public void Record_CapsAtMaxWorldHistory_KeepingNewest()
        {
            var log = new FlightHistoryLog();
            for (int i = 0; i < FlightHistoryLog.MaxWorldHistory + 25; i++)
            {
                log.Record(new FlightHistoryEntry
                {
                    TimestampUtcTicks = i,
                    SenderId = 100L,
                    SenderName = "Alice",
                    RecipientId = 200L,
                    RecipientName = "Bob",
                    ItemName = "Item " + i,
                    Status = "Delivered",
                    Mode = "Box",
                    Reason = ""
                });
            }

            Assert.Equal(FlightHistoryLog.MaxWorldHistory, log.Count);
            var newest = log.ForCharacter(100L, 5);
            Assert.Equal("Item " + (FlightHistoryLog.MaxWorldHistory + 24), newest[0].ItemName);
        }

        [Fact]
        public void ForCharacter_FiltersOutThirdPartyMail_AndReturnsNewestFirst()
        {
            var log = new FlightHistoryLog();
            log.Record(new FlightHistoryEntry { TimestampUtcTicks = 1, SenderId = 1, RecipientId = 2, ItemName = "A", Status = "Delivered", Mode = "Box" });
            log.Record(new FlightHistoryEntry { TimestampUtcTicks = 2, SenderId = 3, RecipientId = 4, ItemName = "Secret", Status = "Delivered", Mode = "Box" });
            log.Record(new FlightHistoryEntry { TimestampUtcTicks = 3, SenderId = 2, RecipientId = 1, ItemName = "B", Status = "Returned", Mode = "Direct", Reason = "full" });

            var forOne = log.ForCharacter(1, 20);
            Assert.Equal(2, forOne.Count);
            Assert.Equal("B", forOne[0].ItemName);
            Assert.Equal("A", forOne[1].ItemName);
        }

        [Fact]
        public void SerializeAndLoad_PreservesPipeCharactersAndUnicode()
        {
            var log = new FlightHistoryLog();
            log.Record(new FlightHistoryEntry
            {
                TimestampUtcTicks = 638700000000000000L,
                SenderId = 42L,
                SenderName = "Åsa | North",
                RecipientId = 99L,
                RecipientName = "Björn",
                ItemName = "Letter | Sealed",
                Status = "Returned",
                Mode = "Box",
                Reason = "inbox | full"
            });

            string[] lines = log.SerializeLines().ToArray();
            var reloaded = new FlightHistoryLog();
            reloaded.LoadLines(lines);

            var entries = reloaded.ForCharacter(42L, 10);
            Assert.Single(entries);
            Assert.Equal("Åsa | North", entries[0].SenderName);
            Assert.Equal("Björn", entries[0].RecipientName);
            Assert.Equal("Letter | Sealed", entries[0].ItemName);
            Assert.Equal("inbox | full", entries[0].Reason);
        }
    }
}
