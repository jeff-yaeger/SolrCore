namespace SolrCore.Models
{
    using QueryBuilder;

    /// <summary>A query added as a filter to every search of a type, unless the search ignores default queries. Add one to <see cref="SolrEntity{T}.DefaultQueries"/>.</summary>
    public class DefaultQuery
    {
        /// <summary>Creates the default query.</summary>
        /// <param name="operator">How the query joins the search.</param>
        /// <param name="query">The query to add.</param>
        public DefaultQuery(QueryOperator @operator, Query query)
        {
            Operator = @operator;
            Query = query;
        }

        /// <summary>How the query joins the search.</summary>
        public QueryOperator Operator { get; set; }
        /// <summary>The query to add.</summary>
        public Query Query { get; set; }
    }
}
