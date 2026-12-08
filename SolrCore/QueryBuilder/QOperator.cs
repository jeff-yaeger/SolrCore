namespace SolrCore.QueryBuilder
{
    public class QOperator : Query
    {
        private readonly string _operator;

        public QOperator(QueryOperator @operator = QueryOperator.Or)
        {
            _operator = @operator == QueryOperator.Or ? "OR" : "AND";
        }

        public override string Render(Builder dto)
        {
            return $"q.op={_operator}";
        }
    }
}
