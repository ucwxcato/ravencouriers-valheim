using System;
using System.Collections.Generic;
using System.Globalization;

namespace RavenCouriers.Items
{
    // Pure C# book model and m_customData codec. BookItem wraps this for Valheim ItemData,
    // while tests can exercise paging, caps, binding, and corrupt-save handling directly.
    internal sealed class BookDocument
    {
        internal const int MaxPages = 20;
        internal const int MaxCharsPerPage = 1200;
        internal const int MaxTitleCharacters = 64;
        internal const int MaxAuthorCharacters = 64;
        internal const string DefaultTitle = "Untitled Book";

        internal const string TitleKey = "rc_book_title";
        internal const string AuthorKey = "rc_book_author";
        internal const string BoundKey = "rc_book_bound";
        internal const string PageCountKey = "rc_book_pages";
        internal const string PageKeyPrefix = "rc_book_p_";

        private readonly List<string> _pages;
        private string _title;

        internal BookDocument()
        {
            _title = DefaultTitle;
            Author = "";
            IsBound = false;
            _pages = new List<string> { "" };
        }

        internal string Title
        {
            get => _title;
            private set => _title = Clamp(value, MaxTitleCharacters, DefaultTitle);
        }

        internal string Author { get; private set; }
        internal bool IsBound { get; private set; }
        internal int PageCount => _pages.Count;
        internal IReadOnlyList<string> Pages => _pages;

        internal static string PageKey(int index) =>
            PageKeyPrefix + index.ToString(CultureInfo.InvariantCulture);

        internal string GetPage(int index)
        {
            return index >= 0 && index < _pages.Count ? _pages[index] : "";
        }

        internal bool SetTitle(string title)
        {
            if (IsBound) return false;
            Title = title ?? "";
            return true;
        }

        internal bool SetPage(int index, string text)
        {
            if (IsBound || index < 0 || index >= _pages.Count) return false;
            _pages[index] = Clamp(text, MaxCharsPerPage, "");
            return true;
        }

        internal bool AddPage()
        {
            return InsertPage(_pages.Count);
        }

        internal bool InsertPage(int index)
        {
            if (IsBound || _pages.Count >= MaxPages) return false;
            index = Math.Max(0, Math.Min(index, _pages.Count));
            _pages.Insert(index, "");
            return true;
        }

        internal bool DeletePage(int index)
        {
            if (IsBound || _pages.Count <= 1 || index < 0 || index >= _pages.Count) return false;
            _pages.RemoveAt(index);
            return true;
        }

        internal bool Bind(string author)
        {
            if (IsBound || string.IsNullOrWhiteSpace(author)) return false;
            Author = Clamp(author.Trim(), MaxAuthorCharacters, "");
            IsBound = true;
            return true;
        }

        internal bool HasContent()
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(_pages[i])) return true;
            }
            return false;
        }

        internal static BookDocument FromCustomData(IDictionary<string, string> customData)
        {
            var book = new BookDocument();
            if (customData == null) return book;

            if (customData.ContainsKey(TitleKey)) book.Title = Read(customData, TitleKey);

            string author = Read(customData, AuthorKey);
            if (!string.IsNullOrWhiteSpace(author)) book.Author = Clamp(author, MaxAuthorCharacters, "");

            book.IsBound = Read(customData, BoundKey) == "1";

            int pageCount = 1;
            if (customData.TryGetValue(PageCountKey, out string rawCount)
                && int.TryParse(rawCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                pageCount = Math.Max(1, Math.Min(MaxPages, parsed));
            }

            book._pages.Clear();
            for (int i = 0; i < pageCount; i++)
            {
                book._pages.Add(Clamp(Read(customData, PageKey(i)), MaxCharsPerPage, ""));
            }
            return book;
        }

        internal Dictionary<string, string> ToCustomData()
        {
            var customData = new Dictionary<string, string>();
            WriteTo(customData);
            return customData;
        }

        // Merge this book into a custom-data dictionary without disturbing flight metadata
        // or unrelated keys. Stale page keys are removed before the current pages are written.
        internal void WriteTo(IDictionary<string, string> customData)
        {
            if (customData == null) return;

            var stale = new List<string>();
            foreach (string key in customData.Keys)
            {
                if (key.StartsWith(PageKeyPrefix, StringComparison.Ordinal))
                {
                    stale.Add(key);
                }
            }
            foreach (string key in stale) customData.Remove(key);

            customData[TitleKey] = Title;
            customData[AuthorKey] = Author ?? "";
            customData[BoundKey] = IsBound ? "1" : "0";
            customData[PageCountKey] = PageCount.ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < _pages.Count; i++)
            {
                customData[PageKey(i)] = _pages[i] ?? "";
            }
        }

        private static string Read(IDictionary<string, string> customData, string key)
        {
            return customData.TryGetValue(key, out string value) ? value ?? "" : "";
        }

        private static string Clamp(string value, int maxCharacters, string fallback)
        {
            if (value == null) return fallback;
            return value.Length <= maxCharacters ? value : value.Substring(0, maxCharacters);
        }
    }
}