namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;
    using System.Linq;

    // Solr reads settings like highlighting and grouping as several separate parameters, so these pieces expand into more than one.
    public abstract class MultiParameterQuery : Query
    {
        private protected MultiParameterQuery()
        {
        }

        public override string Render(Builder dto)
        {
            return string.Join("&", GetParameters(dto).Select(parameter => parameter.Render(dto)));
        }

        public override void Build(Builder dto)
        {
            dto.Sb.Append(Render(dto));
        }

        internal abstract IEnumerable<Query> GetParameters(Builder dto);
    }
}
