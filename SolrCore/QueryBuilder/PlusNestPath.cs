namespace SolrCore.QueryBuilder
{
    using SolrCore.Query;

    /// <summary>Matches nested documents at a path that also match some clauses: <c>(+_nest_path_:/parts +a)</c>.</summary>
    public class PlusNestPath : Query
    {
        private readonly NestPath _path;
        private readonly IQuery[] _queries;

        /// <summary>Creates the clause.</summary>
        /// <param name="path">The path of the nested documents.</param>
        /// <param name="queries">Clauses the nested documents must match.</param>
        public PlusNestPath(NestPath path, params IQuery[] queries)
        {
            _path = path;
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