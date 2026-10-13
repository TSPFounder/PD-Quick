using System;

namespace Applications
{
    public class AppSource
    {
        public string Title { get; set; } = string.Empty;

        public string Author { get; set; } = string.Empty;

        public string ReferenceCode { get; set; } = string.Empty;

        public string Publisher { get; set; } = string.Empty;

        public Uri? Link { get; private set; }

        public DateTime? PublishedOn { get; set; }

        public DateTime LastAccessedOn { get; private set; } = DateTime.UtcNow;

        public string Notes { get; set; } = string.Empty;

        public void UpdateLink(Uri link)
        {
            ArgumentNullException.ThrowIfNull(link);
            Link = link;
            Touch();
        }

        public void Touch() => LastAccessedOn = DateTime.UtcNow;

        public bool MatchesQuery(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return false;
            }

            return Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || Author.Contains(query, StringComparison.OrdinalIgnoreCase)
                || ReferenceCode.Contains(query, StringComparison.OrdinalIgnoreCase)
                || Publisher.Contains(query, StringComparison.OrdinalIgnoreCase);
        }

        public static AppSource FromCitation(string citation)
        {
            if (string.IsNullOrWhiteSpace(citation))
            {
                throw new ArgumentException("Citation cannot be empty.", nameof(citation));
            }

            return new AppSource
            {
                Title = citation.Trim()
            };
        }
    }
}
