namespace SolrCore.QueryBuilder
{
    /// <summary>The operator between clauses that don't have one, Solr's <c>q.op</c> parameter.</summary>
    public class QOperator : Query
    {
        private readonly string _operator;

        /// <summary>Creates the parameter.</summary>
        /// <param name="operator">The operator to use.</param>
        public QOperator(QueryOperator @operator = QueryOperator.Or)
        {
            _operator = @operator == QueryOperator.Or ? "OR" : "AND";
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"q.op={_operator}";
        }
    }
}
