namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;
    using System.Linq;

    // Solr reads settings like highlighting and grouping as several separate parameters, so these pieces expand into more than one.
    /// <summary>A piece of a search that Solr reads as several parameters, such as highlighting or grouping.</summary>
    public abstract class MultiParameterQuery : Query
    {
        private protected MultiParameterQuery()
        {
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return string.Join("&", GetParameters(dto).Select(parameter => parameter.Render(dto)));
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append(Render(dto));
        }

        internal abstract IEnumerable<Query> GetParameters(Builder dto);
    }
}
