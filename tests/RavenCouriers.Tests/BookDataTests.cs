using System.Collections.Generic;
using RavenCouriers.Items;
using Xunit;

namespace RavenCouriers.Tests
{
    public sealed class BookDataTests
    {
        [Fact]
        public void NewBook_HasDefaultTitleSingleBlankPageAndIsUnbound()
        {
            var book = new BookDocument();

            Assert.Equal(BookDocument.DefaultTitle, book.Title);
            Assert.Equal("", book.Author);
            Assert.False(book.IsBound);
            Assert.Equal(1, book.PageCount);
            Assert.Equal("", book.GetPage(0));
            Assert.False(book.HasContent());
        }

        [Fact]
        public void SetTitleAndPage_ClampsToMaxLengths()
        {
            var book = new BookDocument();
            book.SetTitle(new string('A', BookDocument.MaxTitleCharacters + 25));
            book.SetPage(0, new string('B', BookDocument.MaxCharsPerPage + 100));

            Assert.Equal(BookDocument.MaxTitleCharacters, book.Title.Length);
            Assert.Equal(BookDocument.MaxCharsPerPage, book.GetPage(0).Length);
            Assert.True(book.HasContent());
        }

        [Fact]
        public void AddAndDeletePages_RespectMinAndMaxBounds()
        {
            var book = new BookDocument();
            Assert.False(book.DeletePage(0));

            for (int i = 1; i < BookDocument.MaxPages; i++)
            {
                Assert.True(book.AddPage());
                Assert.True(book.SetPage(i, $"Page {i + 1}"));
            }

            Assert.Equal(BookDocument.MaxPages, book.PageCount);
            Assert.False(book.AddPage());

            Assert.True(book.DeletePage(3));
            Assert.Equal(BookDocument.MaxPages - 1, book.PageCount);
            Assert.Equal("Page 5", book.GetPage(3));
        }

        [Fact]
        public void Bind_LocksEditsAndRecordsAuthor()
        {
            var book = new BookDocument();
            book.SetTitle("Saga of the Fjords");
            book.SetPage(0, "First entry.");

            Assert.False(book.Bind("  "));
            Assert.True(book.Bind("  Astrid  "));
            Assert.True(book.IsBound);
            Assert.Equal("Astrid", book.Author);

            Assert.False(book.Bind("SomeoneElse"));
            Assert.False(book.SetTitle("Changed"));
            Assert.False(book.SetPage(0, "Tampered"));
            Assert.False(book.AddPage());
            Assert.False(book.DeletePage(0));
            Assert.Equal("Saga of the Fjords", book.Title);
            Assert.Equal("First entry.", book.GetPage(0));
        }

        [Fact]
        public void CustomDataRoundTrip_PreservesPagesAndUnrelatedFlightKeys()
        {
            var book = new BookDocument();
            book.SetTitle("Field Notes");
            book.SetPage(0, "Meadows");
            for (int i = 1; i < 5; i++)
            {
                Assert.True(book.AddPage());
                Assert.True(book.SetPage(i, "Entry " + i));
            }
            Assert.True(book.Bind("Leif"));

            var customData = new Dictionary<string, string>
            {
                ["rc_f_id"] = "flight-123",
                ["rc_flight_receipt"] = "receipt-999",
                ["rc_book_p_19"] = "stale-page"
            };
            book.WriteTo(customData);

            Assert.Equal("flight-123", customData["rc_f_id"]);
            Assert.Equal("receipt-999", customData["rc_flight_receipt"]);
            Assert.False(customData.ContainsKey("rc_book_p_19"));

            BookDocument loaded = BookDocument.FromCustomData(customData);
            Assert.Equal("Field Notes", loaded.Title);
            Assert.Equal("Leif", loaded.Author);
            Assert.True(loaded.IsBound);
            Assert.Equal(5, loaded.PageCount);
            Assert.Equal("Meadows", loaded.GetPage(0));
            Assert.Equal("Entry 4", loaded.GetPage(4));
        }

        [Theory]
        [InlineData("0", 1)]
        [InlineData("-7", 1)]
        [InlineData("999", BookDocument.MaxPages)]
        [InlineData("not-a-number", 1)]
        public void FromCustomData_ClampsCorruptPageCounts(string rawCount, int expectedPages)
        {
            var customData = new Dictionary<string, string>
            {
                [BookDocument.PageCountKey] = rawCount,
                [BookDocument.PageKey(0)] = "First"
            };

            BookDocument loaded = BookDocument.FromCustomData(customData);
            Assert.Equal(expectedPages, loaded.PageCount);
            Assert.Equal("First", loaded.GetPage(0));
        }
    }
}
