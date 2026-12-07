namespace SolrCore.QueryBuilder
{
    using SolrCore.Query;

    public class PlusNestPath : Query
    {
        private readonly NestPath _path;
        private readonly IQuery[] _queries;

        public PlusNestPath(NestPath path, params IQuery[] queries)
        {
            _path = path;
            _queries = queries;
        }

        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        public override void Build(Builder dto)
        {
            dto.Sb.Append("(+_nest_path_:");
            _path.Build(dto);
            if (_queries != null && _queries.Length > 0)
            {
                foreach (var query in _queries)
                {
                    dto.Sb.Append(" +");
                    query.Build(dto);
                }
            }

            dto.Sb.Append(")");
        }
    }
}