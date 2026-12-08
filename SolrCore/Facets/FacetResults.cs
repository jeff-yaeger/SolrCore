namespace SolrCore.Facets
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Serialization;
    using Serializer;

    [JsonConverter(typeof(FacetResultsConverter))]
    public sealed class FacetResults : IEquatable<FacetResults>
    {
        internal static readonly FacetResults Empty = new FacetResults();

        private readonly IReadOnlyDictionary<string, IReadOnlyList<FacetBucket>> _buckets;
        private readonly IReadOnlyDictionary<string, FacetResults> _queryFacets;
        private readonly IReadOnlyDictionary<string, string> _stats;

        public FacetResults()
            : this(0, new Dictionary<string, IReadOnlyList<FacetBucket>>(), new Dictionary<string, FacetResults>(), new Dictionary<string, string>())
        {
        }

        internal FacetResults(long count, IReadOnlyDictionary<string, IReadOnlyList<FacetBucket>> buckets, IReadOnlyDictionary<string, FacetResults> queryFacets, IReadOnlyDictionary<string, string> stats)
        {
            Count = count;
            _buckets = buckets;
            _queryFacets = queryFacets;
            _stats = stats;
        }

        public long Count { get; }

        internal IReadOnlyDictionary<string, IReadOnlyList<FacetBucket>> Buckets
        {
            get
            {
                return _buckets;
            }
        }

        internal IReadOnlyDictionary<string, FacetResults> QueryFacets
        {
            get
            {
                return _queryFacets;
            }
        }

        internal IReadOnlyDictionary<string, string> Stats
        {
            get
            {
                return _stats;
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
            return GetFacets(name).Count;
        }

        public FacetResults GetFacets(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            return _queryFacets.TryGetValue(name, out var results) ? results : Empty;
        }

        // Solr leaves a stat out when no document has a value for it, so a missing stat is null rather than 0.
        public double? GetStat(string name)
        {
            var text = GetStatText(name);
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        }

        public string? GetStatText(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            if (_stats.ContainsKey(name))
            {
                return ReadStat(name);
            }

            // A stat that ignores a tagged filter comes back inside a query facet with the same name.
            return _queryFacets.TryGetValue(name, out var wrapper) ? wrapper.ReadStat(name) : null;
        }

        public bool Equals(FacetResults? other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return other != null
                && Count == other.Count
                && HaveTheSameEntries(_buckets, other._buckets, (buckets, otherBuckets) => buckets.SequenceEqual(otherBuckets))
                && HaveTheSameEntries(_queryFacets, other._queryFacets, (results, otherResults) => results.Equals(otherResults))
                && HaveTheSameEntries(_stats, other._stats, string.Equals);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as FacetResults);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Count, _buckets.Count, _queryFacets.Count, _stats.Count);
        }

        public override string ToString()
        {
            var names = _buckets.Keys.Concat(_queryFacets.Keys).Concat(_stats.Keys);
            return $"{{ Count = {Count}, Facets = [{string.Join(", ", names)}] }}";
        }

        private string? ReadStat(string name)
        {
            if (!_stats.TryGetValue(name, out var text))
            {
                return null;
            }

            var hasNoValues = _stats.TryGetValue(name + StatFacet.ValueCountSuffix, out var valueCount) && valueCount == "0";
            return hasNoValues ? null : text;
        }

        private static bool HaveTheSameEntries<TValue>(IReadOnlyDictionary<string, TValue> entries, IReadOnlyDictionary<string, TValue> otherEntries, Func<TValue, TValue, bool> areEqual)
        {
            return entries.Count == otherEntries.Count
                && entries.All(entry => otherEntries.TryGetValue(entry.Key, out var otherValue) && areEqual(entry.Value, otherValue));
        }
    }
}
