namespace SolrCore.QueryBuilder
{
    /// <summary>How many nested documents <see cref="Child"/> returns for each parent.</summary>
    public class Limit : Query
    {
        private readonly int _limit;

        /// <summary>Creates the limit.</summary>
        /// <param name="limit">
        /// The most nested documents to return for each parent. Without it, a <see cref="Child"/> with a property name returns them all, up to 10,000 when sorted,
        /// and one without a property name returns 10 on Solr 8 and all of them on Solr 9 and later.
        /// </param>
        public Limit(int limit)
        {
            _limit = limit;
        }

        internal int Value => _limit;

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"limit={_limit}";
        }
    }
}