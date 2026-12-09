namespace SolrCore.QueryBuilder
{
    /// <summary>How many nested documents <see cref="Child"/> returns for each parent.</summary>
    public class Limit : Query
    {
        private readonly int _limit;

        /// <summary>Creates the limit.</summary>
        /// <param name="limit">The most nested documents to return for each parent. Solr returns 10 without it.</param>
        public Limit(int limit)
        {
            _limit = limit;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"limit={_limit}";
        }
    }
}