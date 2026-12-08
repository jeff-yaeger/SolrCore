namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using Facets;
    using Models;

    public static class SolrResponseExtensions
    {
        public static IReadOnlyList<FacetBucket> GetBuckets<TEntity, TValue>(this SolrResponse<TEntity> response, Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(field);
            return response.Facets.GetBuckets(FieldPath.GetFieldName(field));
        }
    }
}
