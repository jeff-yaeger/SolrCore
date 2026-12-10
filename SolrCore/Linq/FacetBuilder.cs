namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using Facets;

    /// <summary>Adds facets inside a bucket of another facet, through its subFacets.</summary>
    /// <typeparam name="TEntity">The document class.</typeparam>
    public sealed class FacetBuilder<TEntity>
    {
        private readonly List<Facet> _facets = new List<Facet>();
        private readonly SavedEnumValues _savedEnumValues;

        internal FacetBuilder(SavedEnumValues savedEnumValues)
        {
            _savedEnumValues = savedEnumValues;
        }

        /// <summary>Counts the documents for each value of a property, most common first. The results are named after the property; read them with <c>GetBuckets(item =&gt; item.Brand)</c>.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="limit">How many values to return, or <see cref="Facets.TermsFacet.AllValues"/>.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>This builder.</returns>
        public FacetBuilder<TEntity> FacetBy<TValue>(Expression<Func<TEntity, TValue>> field, int limit = 10, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateTermsFacet(field, limit, excludeTag: null, subFacets, _savedEnumValues));
        }

        /// <summary>Counts the documents in ranges of a numeric property. The results are named after the property.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="start">The start of the first range.</param>
        /// <param name="end">The end of the last range.</param>
        /// <param name="gap">The size of each range.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>This builder.</returns>
        public FacetBuilder<TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, double start, double end, double gap, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateRangeFacet(field, start, end, gap, excludeTag: null, subFacets, _savedEnumValues));
        }

        /// <summary>Counts the documents in ranges of a date property. The results are named after the property.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="start">The start of the first range.</param>
        /// <param name="end">The end of the last range.</param>
        /// <param name="gap">The size of each range in Solr date math, for example <c>+1MONTH</c>.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>This builder.</returns>
        public FacetBuilder<TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, DateTime start, DateTime end, string gap, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateRangeFacet(field, start, end, gap, excludeTag: null, subFacets, _savedEnumValues));
        }

        /// <summary>Counts the documents that match a condition. Read the count with <c>Facets.GetCount(name)</c>.</summary>
        /// <param name="name">The name the results come back under.</param>
        /// <param name="predicate">The condition, like <c>item =&gt; item.Price &lt; 20</c>.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="NotSupportedException">Part of the condition can't be turned into a Solr query.</exception>
        public FacetBuilder<TEntity> FacetByQuery(string name, Expression<Func<TEntity, bool>> predicate, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateQueryFacet(name, predicate, excludeTag: null, subFacets, _savedEnumValues));
        }

        /// <summary>Works out one number over the bucket's documents, such as the average price. It's named after what it works out, like <c>AveragePrice</c>.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="statistic">What to work out.</param>
        /// <param name="name">A name of your own, needed for two of the same stat on one property.</param>
        /// <returns>This builder.</returns>
        public FacetBuilder<TEntity> FacetStat<TValue>(Expression<Func<TEntity, TValue>> field, FacetStatistic statistic, string? name = null)
        {
            return Facet(CreateStatFacet(field, statistic, name, excludeTag: null));
        }

        /// <summary>Adds a facet built with the classes in <c>SolrCore.Facets</c>.</summary>
        /// <param name="facet">The facet.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentException">Another facet here has the same name.</exception>
        public FacetBuilder<TEntity> Facet(Facet facet)
        {
            ArgumentNullException.ThrowIfNull(facet);
            Facets.Facet.ThrowIfNamesRepeat([.. _facets, facet], nameof(facet));
            _facets.Add(facet);
            return this;
        }

        internal static TermsFacet CreateTermsFacet<TValue>(Expression<Func<TEntity, TValue>> field, int limit, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets, SavedEnumValues savedEnumValues)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new TermsFacet(FieldPath.GetPropertyName(field), FieldPath.GetFieldName(field), limit)
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets, savedEnumValues)
            };
        }

        internal static RangeFacet CreateRangeFacet<TValue>(Expression<Func<TEntity, TValue>> field, double start, double end, double gap, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets, SavedEnumValues savedEnumValues)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new RangeFacet(FieldPath.GetPropertyName(field), FieldPath.GetFieldName(field), start, end, gap)
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets, savedEnumValues)
            };
        }

        internal static RangeFacet CreateRangeFacet<TValue>(Expression<Func<TEntity, TValue>> field, DateTime start, DateTime end, string gap, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets, SavedEnumValues savedEnumValues)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new RangeFacet(FieldPath.GetPropertyName(field), FieldPath.GetFieldName(field), start, end, gap)
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets, savedEnumValues)
            };
        }

        internal static QueryFacet CreateQueryFacet(string name, Expression<Func<TEntity, bool>> predicate, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets, SavedEnumValues savedEnumValues)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return new QueryFacet(name, PredicateTranslator.Translate(predicate, savedEnumValues))
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets, savedEnumValues)
            };
        }

        internal static StatFacet CreateStatFacet<TValue>(Expression<Func<TEntity, TValue>> field, FacetStatistic statistic, string? name, string? excludeTag)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new StatFacet(name ?? GetStatName(field, statistic), statistic, FieldPath.GetFieldName(field))
            {
                ExcludeTag = excludeTag
            };
        }

        // A stat is named after what it works out, like AveragePrice, so GetStat can find it from the same lambda and statistic.
        internal static string GetStatName(LambdaExpression field, FacetStatistic statistic)
        {
            return $"{statistic}{FieldPath.GetPropertyName(field)}";
        }

        private static IReadOnlyList<Facet> Build(Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets, SavedEnumValues savedEnumValues)
        {
            if (subFacets == null)
            {
                return Array.Empty<Facet>();
            }

            return subFacets(new FacetBuilder<TEntity>(savedEnumValues))._facets;
        }
    }
}
