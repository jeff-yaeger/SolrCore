namespace SolrCore.Models
{
    using QueryBuilder;

    public class DefaultQuery
    {
        public DefaultQuery(QueryOperator @operator, Query query)
        {
            Operator = @operator;
            Query = query;
        }

        public QueryOperator Operator { get; set; }
        public Query Query { get; set; }
    }
}
