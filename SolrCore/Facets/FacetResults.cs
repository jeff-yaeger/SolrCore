namespace SolrCore.Facets
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Serialization;
    using Serializer;

    /// <summary>The results of a search's facets, or of the facets inside one bucket or query facet. Look results up by facet name.</summary>
    [JsonConverter(typeof(FacetResultsConverter))]
    public sealed class FacetResults : IEquatable<FacetResults>
    {
        internal static readonly FacetResults Empty = new FacetResults();

        private readonly IReadOnlyDictionary<string, IReadOnlyList<FacetBucket>> _buckets;
        private readonly IReadOnlyDictionary<string, FacetResults> _queryFacets;
        private readonly IReadOnlyDictionary<string, string> _stats;

        /// <summary>Creates empty results.</summary>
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

        /// <summary>How many documents these results cover.</summary>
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
        /// <summary>Finds the buckets of a terms or range facet.</summary>
        /// <param name="name">The facet's name.</param>
        /// <returns>The buckets, or an empty list when there are none.</returns>
        public IReadOnlyList<FacetBucket> GetBuckets(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            return _buckets.TryGetValue(name, out var buckets) ? buckets : Array.Empty<FacetBucket>();
        }

        /// <summary>Finds how many documents a query facet matched.</summary>
        /// <param name="name">The facet's name.</param>
        /// <returns>The count, or 0 when there is no such facet.</returns>
        public long GetCount(string name)
        {
            return GetFacets(name).Count;
        }

        /// <summary>Finds the results of a query facet, including its sub-facets.</summary>
        /// <param name="name">The facet's name.</param>
        /// <returns>The results, or empty results when there is no such facet.</returns>
        public FacetResults GetFacets(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            return _queryFacets.TryGetValue(name, out var results) ? results : Empty;
        }

        // Solr leaves a stat out when no document has a value for it, so a missing stat is null rather than 0.
        /// <summary>Finds the value of a <see cref="StatFacet"/>.</summary>
        /// <param name="name">The stat's name.</param>
        /// <returns>The value, or null when no matching document has a value for the field. Dates give null, so use <see cref="GetStatText(string)"/> for them.</returns>
        public double? GetStat(string name)
        {
            var text = GetStatText(name);
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        }

        /// <summary>Finds the value of a <see cref="StatFacet"/> as Solr wrote it, which is how to read a date.</summary>
        /// <param name="name">The stat's name.</param>
        /// <returns>The value, or null when no matching document has a value for the field.</returns>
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

        /// <summary>Checks whether two results have the same count, buckets, query facets and stats.</summary>
        /// <param name="other">The results to compare with.</param>
        /// <returns>True when they're the same.</returns>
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

        /// <inheritdoc />
        public override bool Equals(object? obj)
        {
            return Equals(obj as FacetResults);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return HashCode.Combine(Count, _buckets.Count, _queryFacets.Count, _stats.Count);
        }

        /// <inheritdoc />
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
