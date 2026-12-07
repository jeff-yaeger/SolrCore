namespace SolrCore
{
    using System;
    using System.Globalization;

    public sealed class SolrCommit
    {
        public static readonly SolrCommit None = new SolrCommit(string.Empty);
        public static readonly SolrCommit Soft = new SolrCommit("?softCommit=true");
        public static readonly SolrCommit Hard = new SolrCommit("?commit=true");

        private readonly string _queryString;

        private SolrCommit(string queryString)
        {
            _queryString = queryString;
        }

        public static SolrCommit Within(TimeSpan delay)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
            var milliseconds = (long)delay.TotalMilliseconds;
            return new SolrCommit($"?commitWithin={milliseconds.ToString(CultureInfo.InvariantCulture)}");
        }

        public string ToQueryString()
        {
            return _queryString;
        }
    }
}
