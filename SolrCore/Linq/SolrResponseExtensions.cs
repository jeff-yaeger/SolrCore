namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using Facets;
    using Models;
    using SolrCore.Query;

    public static class SolrResponseExtensions
    {
        public static IReadOnlyList<FacetBucket> GetBuckets<TEntity, TValue>(this SolrResponse<TEntity> response, Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(field);
            return response.Facets.GetBuckets(FieldPath.GetPropertyName(field));
        }

        public static double? GetStat<TEntity, TValue>(this SolrResponse<TEntity> response, Expression<Func<TEntity, TValue>> field, FacetStatistic statistic)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(field);
            return response.Facets.GetStat(FacetBuilder<TEntity>.GetStatName(field, statistic));
        }

        public static IReadOnlyList<string> GetSnippets<TEntity, TValue>(this SolrResponse<TEntity> response, object id, Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(field);
            return response.GetSnippets(QueryValue.Format(id), FieldPath.GetFieldName(field));
        }
    }
}
