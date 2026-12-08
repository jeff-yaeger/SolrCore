namespace SolrCore.QueryBuilder
{
    using SolrCore.Query;

    /// <summary>Returns each parent's nested documents with it, Solr's <c>[child]</c> transformer. Add it to <see cref="FL"/>.</summary>
    public class Child : Query
    {
        private readonly IQuery[] _queries;

        /// <summary>Creates the transformer.</summary>
        /// <param name="queries">Options such as <see cref="ChildFilter"/>, <see cref="Limit"/> and a field list.</param>
        public Child(params IQuery[] queries)
        {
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
            dto.Sb.Append("[child");
            if (_queries != null && _queries.Length > 0)
            {
                dto.Sb.Append(' ');
                for (var i = 0; i < _queries.Length; i++)
                {
                    _queries[i].Build(dto);
                    if (i != _queries.Length - 1)
                    {
                        dto.Sb.Append(' ');
                    }
                }
            }

            dto.Sb.Append(']');
        }
    }
}