namespace SolrCore
{
    using System;
    using System.Globalization;

    /// <summary>
    /// When Solr makes a write searchable. Pass one to a write, or set <see cref="SolrRepositoryOptions.DefaultCommit"/>.
    /// </summary>
    public sealed class SolrCommit
    {
        /// <summary>Leaves the write for Solr's own autocommit settings.</summary>
        public static readonly SolrCommit None = new SolrCommit(string.Empty);
        /// <summary>Makes the write searchable right away, without waiting for it to be written to disk.</summary>
        public static readonly SolrCommit Soft = new SolrCommit("?softCommit=true");
        /// <summary>Writes to disk and makes the write searchable right away. This is the slowest choice.</summary>
        public static readonly SolrCommit Hard = new SolrCommit("?commit=true");

        private static readonly TimeSpan LongestDelay = TimeSpan.FromMilliseconds(int.MaxValue);

        private readonly string _queryString;

        private SolrCommit(string queryString)
        {
            _queryString = queryString;
        }

        /// <summary>Asks Solr to make the write searchable within this time, which lets it combine commits from many writes.</summary>
        /// <param name="delay">The longest Solr should wait. It's rounded up to a whole number of milliseconds, and to at least 1.</param>
        /// <returns>A commit that sends <c>commitWithin</c>.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="delay"/> is negative, or longer than <see cref="int.MaxValue"/> milliseconds (about 24.8 days), the most Solr reads.</exception>
        public static SolrCommit Within(TimeSpan delay)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(delay, LongestDelay);
            // Solr ignores a commitWithin of 0, so the write would wait for the core's autocommit.
            var milliseconds = Math.Max(1, (int)Math.Ceiling(delay.TotalMilliseconds));
            return new SolrCommit($"?commitWithin={milliseconds.ToString(CultureInfo.InvariantCulture)}");
        }

        /// <summary>Returns the query string this commit adds to an update request, or an empty string.</summary>
        /// <returns>For example <c>?softCommit=true</c>.</returns>
        public string ToQueryString()
        {
            return _queryString;
        }
    }
}
