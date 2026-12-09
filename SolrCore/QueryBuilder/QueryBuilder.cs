namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;
    using System.Linq;
    using SolrCore.Query;

    /// <summary>
    /// A whole Solr search, made from pieces such as <see cref="Q"/>, <see cref="FQ"/>, <see cref="Sort"/>, <see cref="Rows"/> and <see cref="JsonFacet"/>.
    /// Pass it to <c>GetAsync</c>. Without a <see cref="Q"/> it matches every document.
    /// </summary>
    public class QueryBuilder : Query
    {
        private readonly FL? _fields;
        private readonly IList<FQ> _filterQueries = new List<FQ>();
        private readonly Indent _indent;
        private readonly QOperator? _operator;
        private readonly IList<IQuery> _queries = new List<IQuery>();
        private readonly Q _query;
        private readonly Rows? _rows;
        private readonly Sort? _sort;
        private readonly Start? _start;

        /// <summary>Creates the search. When a piece such as <see cref="Rows"/> is given twice, the last one is used, except <see cref="FQ"/>, which adds up.</summary>
        /// <param name="queries">The pieces of the search.</param>
        public QueryBuilder(params IQuery[] queries)
        {
            foreach (var query in queries)
            {
                switch (query)
                {
                    case Indent indent:
                        _indent = indent;
                        break;
                    case Start start:
                        _start = start;
                        break;
                    case Rows rows:
                        _rows = rows;
                        break;
                    case Q q:
                        _query = q;
                        break;
                    case FQ fq:
                        _filterQueries.Add(fq);
                        break;
                    case FL field:
                        _fields = field;
                        break;
                    case Sort sort:
                        _sort = sort;
                        break;
                    case QOperator qOperator:
                        _operator = qOperator;
                        break;
                    default:
                        _queries.Add(query);
                        break;
                }
            }

            _indent ??= new Indent();
            _query ??= new Q(new AllQuery());
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            dto.Sb.Append('?');
            var parameters = GetParametersInOrder(dto).ToArray();
            for (var i = 0; i < parameters.Length; i++)
            {
                parameters[i].Build(dto);
                if (i != parameters.Length - 1)
                {
                    dto.Sb.Append('&');
                }
            }
        }

        /// <summary>Builds the search as Solr parameters, adding the default filters and rows from <paramref name="dto"/>.</summary>
        /// <param name="dto">Holds the field names, default queries and default rows to use.</param>
        /// <returns>The parameters, in the order they're sent.</returns>
        public IReadOnlyList<KeyValuePair<string, string>> BuildParameters(Builder dto)
        {
            var parameters = new List<KeyValuePair<string, string>>();
            foreach (var parameter in GetParametersInOrder(dto))
            {
                var parameterStart = dto.Sb.Length;
                parameter.Build(dto);
                var parameterText = dto.Sb.ToString(parameterStart, dto.Sb.Length - parameterStart);
                var separatorIndex = parameterText.IndexOf('=');
                parameters.Add(separatorIndex < 0
                    ? new KeyValuePair<string, string>(parameterText, string.Empty)
                    : new KeyValuePair<string, string>(parameterText[..separatorIndex], parameterText[(separatorIndex + 1)..]));
            }

            return parameters;
        }

        private static IEnumerable<FQ> GetDefaultFilters(Builder dto)
        {
            if (dto.IgnoreDefaultQueries || dto.DefaultQueries == null)
            {
                return Enumerable.Empty<FQ>();
            }

            return dto.DefaultQueries
                .Where(defaultQuery => defaultQuery.Operator == QueryOperator.And)
                .Select(defaultQuery => new FQ(defaultQuery.Query));
        }

        private IEnumerable<IBuilder> GetParametersInOrder(Builder dto)
        {
            if (_fields != null)
            {
                yield return _fields;
                foreach (var childParameter in _fields.GetChildParameters(dto))
                {
                    yield return childParameter;
                }
            }

            foreach (var filterQuery in _filterQueries)
            {
                yield return filterQuery;
            }

            foreach (var defaultFilter in GetDefaultFilters(dto))
            {
                yield return defaultFilter;
            }

            if (_operator != null)
            {
                yield return _operator;
            }

            yield return _query;

            var rows = _rows ?? (dto.DefaultRows.HasValue ? new Rows(dto.DefaultRows.Value) : null);
            if (rows != null)
            {
                yield return rows;
            }

            if (_sort != null)
            {
                yield return _sort;
            }

            if (_start != null)
            {
                yield return _start;
            }

            yield return _indent;

            foreach (var query in _queries)
            {
                if (query is MultiParameterQuery group)
                {
                    foreach (var parameter in group.GetParameters(dto))
                    {
                        yield return parameter;
                    }

                    continue;
                }

                yield return query;
            }
        }
    }
}
