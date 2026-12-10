namespace SolrCore.QueryBuilder
{
    using SolrCore.Query;

    /// <summary>Which nested documents <see cref="Child"/> returns.</summary>
    public class ChildFilter : Query
    {
        private readonly IQuery _query;

        /// <summary>Creates the filter.</summary>
        /// <param name="query">The nested documents to return.</param>
        public ChildFilter(IQuery query)
        {
            _query = query;
        }

        internal IQuery Query => _query;

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append("childFilter=");
            _query.Build(dto);
        }
    }
}