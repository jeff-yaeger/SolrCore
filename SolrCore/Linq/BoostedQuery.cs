namespace SolrCore.Linq
{
    using System.Globalization;
    using SolrCore.QueryBuilder;

    internal sealed class BoostedQuery : Query
    {
        private readonly double _boost;
        private readonly Query _query;

        public BoostedQuery(Query query, double boost)
        {
            _query = query;
            _boost = boost;
        }

        // The parentheses let any query take a boost, including {!parent} queries and ones that already start with a clause like *:*.
        public override string Render(Builder builder)
        {
            return $"({_query.Render(new Builder(builder.Translations))})^{_boost.ToString(CultureInfo.InvariantCulture)}";
        }
    }
}
