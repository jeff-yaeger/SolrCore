namespace SolrCore.QueryBuilder
{
    using SolrCore.Query;

    /// <summary>Leaves out documents that match a clause: <c>NOT a</c>.</summary>
    public class NotOperator : Query
    {
        private readonly IQuery _query;

        /// <summary>Creates the clause.</summary>
        /// <param name="query">The clause to leave out.</param>
        public NotOperator(IQuery query)
        {
            _query = query;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append(" NOT ");
            _query.Build(dto);
        }
    }
}