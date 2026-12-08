namespace SolrCore.Linq
{
    using SolrCore.QueryBuilder;

    internal sealed class NegatedQuery : Query
    {
        private readonly Query _query;

        public NegatedQuery(Query query)
        {
            _query = query;
        }

        public override string Render(Builder builder)
        {
            return Render(Build, builder);
        }

        // Solr matches nothing for a clause that only excludes, so start from every document and take the matches away.
        public override void Build(Builder builder)
        {
            builder.Sb.Append("(*:* -(");
            _query.Build(builder);
            builder.Sb.Append("))");
        }
    }
}
