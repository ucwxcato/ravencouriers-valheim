using RavenCouriers.Items;
using Xunit;

namespace RavenCouriers.Tests
{
    public sealed class WaxSealCatalogTests
    {
        [Theory]
        [InlineData(null, "crimson")]
        [InlineData("", "crimson")]
        [InlineData("unknown", "crimson")]
        [InlineData("CRIMSON", "crimson")]
        [InlineData(" pine ", "pine")]
        [InlineData("gold", "gold")]
        [InlineData("charcoal", "charcoal")]
        [InlineData("cobalt", "cobalt")]
        public void NormalizeColorId_FallsBackToCrimson(string input, string expected)
        {
            Assert.Equal(expected, WaxSealCatalog.NormalizeColorId(input));
        }

        [Theory]
        [InlineData(null, "rc")]
        [InlineData("", "rc")]
        [InlineData("missing", "rc")]
        [InlineData("RC", "rc")]
        [InlineData(" raven ", "raven")]
        [InlineData("shield", "shield")]
        [InlineData("rune", "rune")]
        [InlineData("crown", "crown")]
        public void NormalizeEmblemId_FallsBackToRc(string input, string expected)
        {
            Assert.Equal(expected, WaxSealCatalog.NormalizeEmblemId(input));
        }

        [Fact]
        public void NextColorId_CyclesThroughAllColors()
        {
            string current = WaxSealCatalog.DefaultColorId;
            for (int i = 0; i < WaxSealCatalog.Colors.Count; i++)
            {
                current = WaxSealCatalog.NextColorId(current);
            }
            Assert.Equal(WaxSealCatalog.DefaultColorId, current);
        }

        [Fact]
        public void NextEmblemId_CyclesThroughAllEmblems()
        {
            string current = WaxSealCatalog.DefaultEmblemId;
            for (int i = 0; i < WaxSealCatalog.Emblems.Count; i++)
            {
                current = WaxSealCatalog.NextEmblemId(current);
            }
            Assert.Equal(WaxSealCatalog.DefaultEmblemId, current);
        }

        [Fact]
        public void GetColorAndEmblem_ReturnValidMetadataForUnknownIds()
        {
            WaxSealColor color = WaxSealCatalog.GetColor("not-a-color");
            WaxSealEmblem emblem = WaxSealCatalog.GetEmblem("not-an-emblem");

            Assert.Equal("crimson", color.Id);
            Assert.Equal("Crimson", color.DisplayName);
            Assert.Equal("rc", emblem.Id);
            Assert.Equal("RC", emblem.Monogram);
        }
    }
}
