namespace SolrCore.QueryBuilder
{
    using SolrCore.Query;

    /// <summary>Writes clauses one after another with spaces, so <see cref="QOperator"/> decides how they join. Values that can be quoted are quoted.</summary>
    public class SameOperatorQuery : Query
    {
        private readonly IQuery[] _queries;

        /// <summary>Creates the query.</summary>
        /// <param name="queries">The clauses.</param>
        public SameOperatorQuery(params IQuery[] queries)
        {
            _queries = queries;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            for (var i = 0; i < _queries.Length; i++)
            {
                if (i > 0)
                {
                    dto.Sb.Append(' ');
                }

                if (_queries[i] is IQuote quote)
                {
                    dto.Sb.Append(quote.RenderQuoted(dto));
                }
                else
                {
                    _queries[i].Build(dto);
                }
            }
        }
    }
}