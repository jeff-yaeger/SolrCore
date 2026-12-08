namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using Facets;
    using Models;
    using SolrCore.Query;

    /// <summary>Reads facets, stats and highlighting from a response by property rather than by name.</summary>
    public static class SolrResponseExtensions
    {
        /// <summary>Finds the buckets of a facet added with <c>FacetBy</c> or <c>FacetByRange</c>.</summary>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="response">The response.</param>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>The buckets, or an empty list when there are none.</returns>
        public static IReadOnlyList<FacetBucket> GetBuckets<TEntity, TValue>(this SolrResponse<TEntity> response, Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(field);
            return response.Facets.GetBuckets(FieldPath.GetPropertyName(field));
        }

        /// <summary>Finds a stat added with <c>FacetStat</c> without a name of your own.</summary>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="response">The response.</param>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="statistic">The statistic.</param>
        /// <returns>The value, or null when no matching document has a value for the property.</returns>
        public static double? GetStat<TEntity, TValue>(this SolrResponse<TEntity> response, Expression<Func<TEntity, TValue>> field, FacetStatistic statistic)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(field);
            return response.Facets.GetStat(FacetBuilder<TEntity>.GetStatName(field, statistic));
        }

        /// <summary>Finds the highlighted snippets of one property in one document.</summary>
        /// <typeparam name="TEntity">The document class.</typeparam>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="response">The response.</param>
        /// <param name="id">The document's id.</param>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>The snippets, or an empty list when the property had nothing to highlight.</returns>
        public static IReadOnlyList<string> GetSnippets<TEntity, TValue>(this SolrResponse<TEntity> response, object id, Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(field);
            return response.GetSnippets(QueryValue.Format(id), FieldPath.GetFieldName(field));
        }
    }
}
