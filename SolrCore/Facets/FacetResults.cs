namespace SolrCore.Facets
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Serializer;

    [JsonConverter(typeof(FacetResultsConverter))]
    public sealed class FacetResults
    {
        internal static readonly FacetResults Empty = new FacetResults();

        private readonly IReadOnlyDictionary<string, IReadOnlyList<FacetBucket>> _buckets;
        private readonly IReadOnlyDictionary<string, long> _counts;

        public FacetResults()
            : this(0, new Dictionary<string, IReadOnlyList<FacetBucket>>(), new Dictionary<string, long>())
        {
        }

        internal FacetResults(long count, IReadOnlyDictionary<string, IReadOnlyList<FacetBucket>> buckets, IReadOnlyDictionary<string, long> counts)
        {
            Count = count;
            _buckets = buckets;
            _counts = counts;
        }

        public long Count { get; }

        internal IReadOnlyDictionary<string, IReadOnlyList<FacetBucket>> Buckets
        {
            get
            {
                return _buckets;
            }
        }

        internal IReadOnlyDictionary<string, long> Counts
        {
            get
            {
                return _counts;
            }
        }

        // Solr leaves a facet out entirely when nothing matched the search, so a missing name means no buckets rather than an error.
        public IReadOnlyList<FacetBucket> GetBuckets(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            return _buckets.TryGetValue(name, out var buckets) ? buckets : Array.Empty<FacetBucket>();
        }

        public long GetCount(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            return _counts.TryGetValue(name, out var count) ? count : 0;
        }
    }
}
