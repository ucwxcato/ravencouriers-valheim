using System;
using System.Collections.Generic;

namespace RavenCouriers.Items
{
    internal sealed class WaxSealColor
    {
        internal string Id { get; }
        internal string DisplayName { get; }
        internal byte R { get; }
        internal byte G { get; }
        internal byte B { get; }
        internal byte MarkR { get; }
        internal byte MarkG { get; }
        internal byte MarkB { get; }

        internal WaxSealColor(string id, string displayName, byte r, byte g, byte b, byte markR, byte markG, byte markB)
        {
            Id = id;
            DisplayName = displayName;
            R = r;
            G = g;
            B = b;
            MarkR = markR;
            MarkG = markG;
            MarkB = markB;
        }
    }

    internal sealed class WaxSealEmblem
    {
        internal string Id { get; }
        internal string DisplayName { get; }
        internal string Monogram { get; }

        internal WaxSealEmblem(string id, string displayName, string monogram)
        {
            Id = id;
            DisplayName = displayName;
            Monogram = monogram;
        }
    }

    // Pure C# catalog of wax seal colors and emblems. Defaults to Crimson + RC for 0.1.0 compatibility.
    internal static class WaxSealCatalog
    {
        internal const string DefaultColorId = "crimson";
        internal const string DefaultEmblemId = "rc";

        internal static readonly IReadOnlyList<WaxSealColor> Colors = new[]
        {
            new WaxSealColor("crimson", "Crimson", 146, 52, 42, 232, 198, 150),
            new WaxSealColor("pine", "Pine", 42, 92, 62, 228, 212, 168),
            new WaxSealColor("gold", "Gold", 188, 144, 48, 72, 42, 18),
            new WaxSealColor("charcoal", "Charcoal", 48, 46, 48, 224, 210, 176),
            new WaxSealColor("cobalt", "Cobalt", 44, 78, 142, 230, 214, 176)
        };

        internal static readonly IReadOnlyList<WaxSealEmblem> Emblems = new[]
        {
            new WaxSealEmblem("rc", "RC", "RC"),
            new WaxSealEmblem("raven", "Raven", "RV"),
            new WaxSealEmblem("shield", "Shield", "SH"),
            new WaxSealEmblem("rune", "Rune", "RN"),
            new WaxSealEmblem("crown", "Crown", "CR")
        };

        internal static string NormalizeColorId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return DefaultColorId;
            string trimmed = id.Trim().ToLowerInvariant();
            for (int i = 0; i < Colors.Count; i++)
            {
                if (Colors[i].Id == trimmed) return trimmed;
            }
            return DefaultColorId;
        }

        internal static string NormalizeEmblemId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return DefaultEmblemId;
            string trimmed = id.Trim().ToLowerInvariant();
            for (int i = 0; i < Emblems.Count; i++)
            {
                if (Emblems[i].Id == trimmed) return trimmed;
            }
            return DefaultEmblemId;
        }

        internal static WaxSealColor GetColor(string id)
        {
            string normalized = NormalizeColorId(id);
            for (int i = 0; i < Colors.Count; i++)
            {
                if (Colors[i].Id == normalized) return Colors[i];
            }
            return Colors[0];
        }

        internal static WaxSealEmblem GetEmblem(string id)
        {
            string normalized = NormalizeEmblemId(id);
            for (int i = 0; i < Emblems.Count; i++)
            {
                if (Emblems[i].Id == normalized) return Emblems[i];
            }
            return Emblems[0];
        }

        internal static string NextColorId(string current)
        {
            string normalized = NormalizeColorId(current);
            for (int i = 0; i < Colors.Count; i++)
            {
                if (Colors[i].Id == normalized) return Colors[(i + 1) % Colors.Count].Id;
            }
            return DefaultColorId;
        }

        internal static string NextEmblemId(string current)
        {
            string normalized = NormalizeEmblemId(current);
            for (int i = 0; i < Emblems.Count; i++)
            {
                if (Emblems[i].Id == normalized) return Emblems[(i + 1) % Emblems.Count].Id;
            }
            return DefaultEmblemId;
        }
    }
}
