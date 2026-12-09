namespace SolrCore.QueryBuilder
{
    using System.Globalization;
    using SolrCore.Query;

    /// <summary>Makes matches of a clause count more, or less, toward the relevance score: <c>a^2</c>.</summary>
    public class Boost : Query
    {
        private readonly double _boost;
        private readonly IQuery _query;

        /// <summary>Creates the boost.</summary>
        /// <param name="query">The clause.</param>
        /// <param name="boost">The weight, written with one decimal place. Above 1 counts more.</param>
        public Boost(IQuery query, double boost)
        {
            _query = query;
            _boost = boost;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            _query.Build(dto);
            dto.Sb.Append('^').Append(_boost.ToString(CultureInfo.InvariantCulture));
        }
    }
}