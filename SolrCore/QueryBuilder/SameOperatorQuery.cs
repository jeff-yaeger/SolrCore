namespace SolrCore.QueryBuilder
{
    using SolrCore.Query;

    public class SameOperatorQuery : Query
    {
        private readonly IQuery[] _queries;

        public SameOperatorQuery(params IQuery[] queries)
        {
            _queries = queries;
        }

        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        public override void Build(Builder dto)
        {
            for (var i = 0; i < _queries.Length; i++)
            {
                if (_queries[i] is IQuote quote)
                {
                    quote.AddQuotes();
                }

                if (i > 0)
                {
                    dto.Sb.Append(' ');
                }

                _queries[i].Build(dto);
            }
        }
    }
}