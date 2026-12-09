namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SolrCore.Linq;
    using SolrCore.Query;

    /// <summary>Returns each parent's nested documents with it, Solr's <c>[child]</c> transformer. Add it to <see cref="FL"/>.</summary>
    public class Child : Query
    {
        private const string IdField = "id";

        private readonly string? _propertyName;
        private readonly IQuery[] _queries;

        /// <summary>Creates the transformer for every nested document property.</summary>
        /// <param name="queries">
        /// Options such as <see cref="ChildFilter"/>, <see cref="Limit"/> and a field list. Solr ignores a <see cref="Sort"/> here.
        /// To sort the children, use the constructor that takes a property name.
        /// </param>
        public Child(params IQuery[] queries)
        {
            _queries = queries;
        }

        /// <summary>
        /// Returns one nested document property, like <c>nameof(Item.Parts)</c>, the way LINQ's IncludeChildren does.
        /// Add <see cref="Sort"/> or <see cref="Sort{T}"/> to sort the children, and <see cref="Start"/> to skip some.
        /// Missing values sort the way C# sorts null, and children that tie stay in the order they were saved.
        /// With a sort, a <see cref="Start"/>, or a parent <see cref="FL"/> that lists its fields, Solr's [child] transformer can't do the job, so this uses [subquery]:
        /// it returns at most 10,000 children for each parent unless <see cref="Limit"/> asks for more, and adds the id to the parent's fields.
        /// Otherwise it uses [child] and returns every child unless <see cref="Limit"/> says otherwise.
        /// </summary>
        /// <param name="propertyName">The property that holds the nested documents, or its Solr field name.</param>
        /// <param name="queries">Any of <see cref="ChildFilter"/>, <see cref="Sort"/>, <see cref="Sort{T}"/>, <see cref="Start"/>, <see cref="Limit"/> and a <see cref="FL"/> for the children's fields.</param>
        /// <exception cref="ArgumentException"><paramref name="propertyName"/> is empty, or a part isn't one of those.</exception>
        public Child(string propertyName, params IQuery[] queries)
        {
            ArgumentException.ThrowIfNullOrEmpty(propertyName);
            ArgumentNullException.ThrowIfNull(queries);
            var unsupported = queries.FirstOrDefault(query => query is not (ChildFilter or IChildSort or Start or Limit or FL));
            if (unsupported != null)
            {
                throw new ArgumentException($"A Child for {propertyName} can hold ChildFilter, Sort, Start, Limit and FL, not {unsupported.GetType().Name}.", nameof(queries));
            }

            _propertyName = propertyName;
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
            Build(dto, parentListsFields: false);
        }

        internal void Build(Builder dto, bool parentListsFields)
        {
            if (_propertyName != null)
            {
                // A subquery finds the children by the parent's id, and finds none when the parent's field list leaves the id out.
                var children = CreateChildDocuments(dto, parentListsFields);
                dto.Sb.Append(children.UsesSubquery ? $"{IdField},{children.CreateTransformer().Render(dto)}" : children.CreateTransformer().Render(dto));
                return;
            }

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

        internal IEnumerable<Query> GetParameters(Builder dto, bool parentListsFields)
        {
            return _propertyName == null ? Enumerable.Empty<Query>() : CreateChildDocuments(dto, parentListsFields).CreateParameters();
        }

        private ChildDocuments CreateChildDocuments(Builder dto, bool parentListsFields)
        {
            var filters = _queries.OfType<ChildFilter>().Select(childFilter => childFilter.Query).ToArray();
            var filter = filters.Length switch
            {
                0 => null,
                1 => filters[0],
                _ => new AndOperator(filters)
            };
            return ChildDocuments.Create(
                GetFieldName(_propertyName!, dto.Translations),
                filter,
                _queries.OfType<Limit>().LastOrDefault()?.Value,
                _queries.OfType<Start>().LastOrDefault()?.Value,
                _queries.OfType<IChildSort>().Select(sort => sort.GetSortField(dto)),
                _queries.OfType<FL>().LastOrDefault(),
                parentListsFields);
        }
    }
}
