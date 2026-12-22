using System;

namespace RavenCouriers.Flight
{
    // Pure flight math. No Unity types, so it can be unit-tested without the game.
    // A flight is one outbound leg (sender coop -> destination coop) followed by one return leg
    // (destination -> sender), each lasting durationSec. Times are absolute server seconds.
    public readonly struct Vec3
    {
        public readonly double X, Y, Z;

        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, double t) => new Vec3(
            a.X + (b.X - a.X) * t,
            a.Y + (b.Y - a.Y) * t,
            a.Z + (b.Z - a.Z) * t);
    }

    public enum FlightPhase
    {
        Outbound,
        Returning,
        Returned
    }

    public static class FlightRules
    {
        public static FlightPhase PhaseAt(double now, double departedAt, double durationSec)
        {
            ValidateDuration(durationSec);
            if (now < departedAt + durationSec) return FlightPhase.Outbound;
            if (now < departedAt + 2 * durationSec) return FlightPhase.Returning;
            return FlightPhase.Returned;
        }

        // Time when the items arrive at the destination.
        public static double ArrivalTime(double departedAt, double durationSec)
        {
            ValidateDuration(durationSec);
            return departedAt + durationSec;
        }

        // Time when the raven is back at the sender's nest.
        public static double ReturnTime(double departedAt, double durationSec)
        {
            ValidateDuration(durationSec);
            return departedAt + 2 * durationSec;
        }

        // Two-speed flight: item reaches the recipient after outboundSec, and the raven
        // is home after outboundSec + returnSec.
        public static double ReturnTime(double departedAt, double outboundSec, double returnSec)
        {
            ValidateDuration(outboundSec);
            ValidateDuration(returnSec);
            return departedAt + outboundSec + returnSec;
        }

        // Visible position of the raven. Computed from absolute time, so every client agrees without per-frame sync.
        public static Vec3 PositionAt(Vec3 senderCoop, Vec3 destCoop, double now, double departedAt, double durationSec)
        {
            ValidateDuration(durationSec);
            if (now <= departedAt) return senderCoop;

            double elapsed = now - departedAt;
            if (elapsed < durationSec)
            {
                return Vec3.Lerp(senderCoop, destCoop, elapsed / durationSec);
            }
            if (elapsed < 2 * durationSec)
            {
                return Vec3.Lerp(destCoop, senderCoop, (elapsed - durationSec) / durationSec);
            }
            return senderCoop;
        }

        public static Vec3 PositionAt(Vec3 senderCoop, Vec3 destCoop, double now, double departedAt,
            double outboundSec, double returnSec)
        {
            ValidateDuration(outboundSec);
            ValidateDuration(returnSec);
            if (now <= departedAt) return senderCoop;

            double elapsed = now - departedAt;
            if (elapsed < outboundSec)
            {
                return Vec3.Lerp(senderCoop, destCoop, elapsed / outboundSec);
            }
            if (elapsed < outboundSec + returnSec)
            {
                return Vec3.Lerp(destCoop, senderCoop, (elapsed - outboundSec) / returnSec);
            }
            return senderCoop;
        }

        // True once, when the arrival time has passed and the flight has not yet been delivered.
        // The caller records delivery before moving items, so a repeated tick cannot deliver twice.
        public static bool ShouldDeliver(double now, double departedAt, double durationSec, bool alreadyDelivered)
        {
            if (alreadyDelivered) return false;
            return now >= ArrivalTime(departedAt, durationSec);
        }

        private static void ValidateDuration(double durationSec)
        {
            if (!(durationSec > 0) || double.IsNaN(durationSec) || double.IsInfinity(durationSec))
            {
                throw new ArgumentOutOfRangeException(nameof(durationSec), "Flight duration must be a positive, finite number of seconds.");
            }
        }
    }
}
