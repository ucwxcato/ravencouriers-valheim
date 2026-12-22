using System;
using RavenCouriers.Flight;
using Xunit;

namespace RavenCouriers.Tests
{
    public class FlightRulesTests
    {
        private static readonly Vec3 Sender = new Vec3(0, 0, 0);
        private static readonly Vec3 Dest = new Vec3(100, 0, 0);
        private const double Depart = 1000;
        private const double Duration = 300;

        private static void AssertNear(double expected, double actual) =>
            Assert.True(Math.Abs(expected - actual) < 1e-9, $"expected {expected} but was {actual}");

        [Fact]
        public void PositionIsSenderBeforeDeparture()
        {
            var p = FlightRules.PositionAt(Sender, Dest, Depart - 10, Depart, Duration);
            AssertNear(0, p.X);
        }

        [Fact]
        public void PositionIsSenderAtDeparture()
        {
            var p = FlightRules.PositionAt(Sender, Dest, Depart, Depart, Duration);
            AssertNear(0, p.X);
        }

        [Fact]
        public void PositionIsMidwayAtHalfDuration()
        {
            var p = FlightRules.PositionAt(Sender, Dest, Depart + Duration / 2, Depart, Duration);
            AssertNear(50, p.X);
        }

        [Fact]
        public void PositionIsDestinationAtArrival()
        {
            var p = FlightRules.PositionAt(Sender, Dest, Depart + Duration, Depart, Duration);
            AssertNear(100, p.X);
        }

        [Fact]
        public void PositionIsMidwayOnReturnLeg()
        {
            var p = FlightRules.PositionAt(Sender, Dest, Depart + Duration * 1.5, Depart, Duration);
            AssertNear(50, p.X);
        }

        [Fact]
        public void PositionIsSenderAfterReturn()
        {
            var p = FlightRules.PositionAt(Sender, Dest, Depart + 2 * Duration, Depart, Duration);
            AssertNear(0, p.X);
        }

        [Fact]
        public void PhaseMovesFromOutboundToReturningToReturned()
        {
            Assert.Equal(FlightPhase.Outbound, FlightRules.PhaseAt(Depart + 1, Depart, Duration));
            Assert.Equal(FlightPhase.Returning, FlightRules.PhaseAt(Depart + Duration + 1, Depart, Duration));
            Assert.Equal(FlightPhase.Returned, FlightRules.PhaseAt(Depart + 2 * Duration + 1, Depart, Duration));
        }

        [Fact]
        public void ArrivalAndReturnTimesFollowDuration()
        {
            AssertNear(Depart + Duration, FlightRules.ArrivalTime(Depart, Duration));
            AssertNear(Depart + 2 * Duration, FlightRules.ReturnTime(Depart, Duration));
        }

        [Fact]
        public void SeparateOutboundAndReturnDurationsAreIndependent()
        {
            const double outbound = 10;
            const double back = 30;
            AssertNear(Depart + outbound, FlightRules.ArrivalTime(Depart, outbound));
            AssertNear(Depart + outbound + back, FlightRules.ReturnTime(Depart, outbound, back));
            AssertNear(50, FlightRules.PositionAt(Sender, Dest, Depart + 5, Depart, outbound, back).X);
            AssertNear(50, FlightRules.PositionAt(Sender, Dest, Depart + outbound + back / 2, Depart, outbound, back).X);
            AssertNear(0, FlightRules.PositionAt(Sender, Dest, Depart + outbound + back, Depart, outbound, back).X);
        }

        [Fact]
        public void DeliveryHappensOnlyAfterArrival()
        {
            Assert.False(FlightRules.ShouldDeliver(Depart + Duration - 1, Depart, Duration, alreadyDelivered: false));
            Assert.True(FlightRules.ShouldDeliver(Depart + Duration, Depart, Duration, alreadyDelivered: false));
        }

        [Fact]
        public void DeliveryNeverRepeatsOnceRecorded()
        {
            Assert.False(FlightRules.ShouldDeliver(Depart + Duration * 5, Depart, Duration, alreadyDelivered: true));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void RejectsNonPositiveOrNonFiniteDuration(double bad)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => FlightRules.PhaseAt(Depart, Depart, bad));
        }
    }
}
