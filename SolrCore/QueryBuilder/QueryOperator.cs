namespace SolrCore.QueryBuilder
{
    /// <summary>How clauses are joined.</summary>
    public enum QueryOperator
    {
        /// <summary>A document matches if any clause matches.</summary>
        Or = 1,
        /// <summary>A document matches only if every clause matches.</summary>
        And = 2
    }
}
