namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using Facets;

    public sealed class FacetBuilder<TEntity>
    {
        private readonly List<Facet> _facets = new List<Facet>();

        internal FacetBuilder()
        {
        }

        public FacetBuilder<TEntity> FacetBy<TValue>(Expression<Func<TEntity, TValue>> field, int limit = 10, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateTermsFacet(field, limit, excludeTag: null, subFacets));
        }

        public FacetBuilder<TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, double start, double end, double gap, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateRangeFacet(field, start, end, gap, excludeTag: null, subFacets));
        }

        public FacetBuilder<TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, DateTime start, DateTime end, string gap, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateRangeFacet(field, start, end, gap, excludeTag: null, subFacets));
        }

        public FacetBuilder<TEntity> FacetByQuery(string name, Expression<Func<TEntity, bool>> predicate, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(CreateQueryFacet(name, predicate, excludeTag: null, subFacets));
        }

        public FacetBuilder<TEntity> FacetStat<TValue>(Expression<Func<TEntity, TValue>> field, FacetStatistic statistic, string? name = null)
        {
            return Facet(CreateStatFacet(field, statistic, name, excludeTag: null));
        }

        public FacetBuilder<TEntity> Facet(Facet facet)
        {
            ArgumentNullException.ThrowIfNull(facet);
            Facets.Facet.ThrowIfNamesRepeat([.. _facets, facet], nameof(facet));
            _facets.Add(facet);
            return this;
        }

        internal static TermsFacet CreateTermsFacet<TValue>(Expression<Func<TEntity, TValue>> field, int limit, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new TermsFacet(FieldPath.GetPropertyName(field), FieldPath.GetFieldName(field), limit)
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets)
            };
        }

        internal static RangeFacet CreateRangeFacet<TValue>(Expression<Func<TEntity, TValue>> field, double start, double end, double gap, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new RangeFacet(FieldPath.GetPropertyName(field), FieldPath.GetFieldName(field), start, end, gap)
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets)
            };
        }

        internal static RangeFacet CreateRangeFacet<TValue>(Expression<Func<TEntity, TValue>> field, DateTime start, DateTime end, string gap, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets)
        {
            ArgumentNullException.ThrowIfNull(field);
            return new RangeFacet(FieldPath.GetPropertyName(field), FieldPath.GetFieldName(field), start, end, gap)
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets)
            };
        }

        internal static QueryFacet CreateQueryFacet(string name, Expression<Func<TEntity, bool>> predicate, string? excludeTag, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return new QueryFacet(name, PredicateTranslator.Translate(predicate))
            {
                ExcludeTag = excludeTag,
                SubFacets = Build(subFacets)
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

        private static IReadOnlyList<Facet> Build(Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets)
        {
            if (subFacets == null)
            {
                return Array.Empty<Facet>();
            }

            return subFacets(new FacetBuilder<TEntity>())._facets;
        }
    }
}
