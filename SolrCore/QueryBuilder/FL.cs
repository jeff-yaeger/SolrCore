namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;
    using System.Linq;
    using SolrCore.Query;

    /// <summary>The fields to return, Solr's <c>fl</c> parameter. Without <see cref="Fields"/> it returns every stored field. Add <see cref="Child"/> to return nested documents.</summary>
    public class FL : Query
    {
        private readonly FieldsBase? _fields;
        private readonly IList<IQuery> _queries = new List<IQuery>();

        /// <summary>Creates the field list.</summary>
        /// <param name="queries">A <see cref="Fields"/> or <see cref="Fields{T}"/>, and transformers such as <see cref="Child"/>.</param>
        public FL(params IQuery[] queries)
        {
            foreach (var query in queries)
            {
                if (_fields == null && query is FieldsBase fieldsBase)
                {
                    _fields = fieldsBase;
                }
                else
                {
                    _queries.Add(query);
                }
            }
        }

        private bool ListsFields => _fields != null && !_fields.IncludesEveryField;

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append("fl=");
            if (_fields != null)
            {
                _fields.Build(dto);
            }
            else
            {
                dto.Sb.Append('*');
            }

            if (_queries != null && _queries.Count > 0)
            {
                dto.Sb.Append(',');
                for (var i = 0; i < _queries.Count; i++)
                {
                    if (_queries[i] is Child child)
                    {
                        child.Build(dto, ListsFields);
                    }
                    else
                    {
                        _queries[i].Build(dto);
                    }

                    if (i != _queries.Count - 1)
                    {
                        dto.Sb.Append(',');
                    }
                }
            }
        }

        // A Child for one property sends its filter and sort as parameters of their own, next to fl.
        internal IEnumerable<Query> GetChildParameters(Builder dto)
        {
            return _queries.OfType<Child>().SelectMany(child => child.GetParameters(dto, ListsFields));
        }
    }
}