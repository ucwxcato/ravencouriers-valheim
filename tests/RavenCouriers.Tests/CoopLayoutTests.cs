using System;
using RavenCouriers.Coop;
using Xunit;

namespace RavenCouriers.Tests
{
    public class CoopLayoutTests
    {
        [Fact]
        public void DefaultLayoutMatchesThePlan()
        {
            Assert.Equal(new SlotRange(0, 8), CoopLayout.Outbox);
            Assert.Equal(new SlotRange(8, 1), CoopLayout.Nest);
            Assert.Equal(new SlotRange(9, 16), CoopLayout.Inbox(16));
            Assert.Equal(new SlotRange(25, 8), CoopLayout.Flight(16));
        }

        [Fact]
        public void SectionsNeverOverlapAndAlwaysFitTheContainer()
        {
            for (int inbox = CoopLayout.MinInboxSlots; inbox <= CoopLayout.MaxInboxSlots; inbox++)
            {
                SlotRange[] sections =
                {
                    CoopLayout.Outbox,
                    CoopLayout.Nest,
                    CoopLayout.Inbox(inbox),
                    CoopLayout.Flight(inbox)
                };

                for (int i = 0; i < sections.Length; i++)
                {
                    Assert.True(sections[i].End <= CoopLayout.TotalSlots,
                        $"inbox {inbox}: section {i} ends at {sections[i].End}, past {CoopLayout.TotalSlots}");
                    for (int j = i + 1; j < sections.Length; j++)
                    {
                        Assert.True(sections[i].End <= sections[j].Start || sections[j].End <= sections[i].Start,
                            $"inbox {inbox}: sections {i} and {j} overlap");
                    }
                }
            }
        }

        [Fact]
        public void IndexOfNumbersSlotsRowByRow()
        {
            Assert.Equal(0, CoopLayout.IndexOf(0, 0));
            Assert.Equal(7, CoopLayout.IndexOf(7, 0));
            Assert.Equal(8, CoopLayout.IndexOf(0, 1));
            Assert.True(CoopLayout.Nest.Contains(CoopLayout.IndexOf(0, 1)));
        }

        [Theory]
        [InlineData(3)]
        [InlineData(33)]
        public void RejectsInboxSizesOutsideTheRange(int bad)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CoopLayout.Inbox(bad));
            Assert.Throws<ArgumentOutOfRangeException>(() => CoopLayout.Flight(bad));
        }
    }
}
