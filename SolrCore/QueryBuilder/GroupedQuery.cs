namespace SolrCore.QueryBuilder
{
    internal class GroupedQuery : Query
    {
        private readonly Query _query;

        public GroupedQuery(Query query)
        {
            _query = query;
        }

        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        public override void Build(Builder dto)
        {
            dto.Sb.Append('(');
            _query.Build(dto);
            dto.Sb.Append(')');
        }
    }
}
