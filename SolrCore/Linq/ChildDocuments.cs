namespace SolrCore.Linq
{
    using System.Globalization;
    using SolrCore.QueryBuilder;

    // Asks Solr's [child] transformer for one property's nested documents. The filter goes in its own parameter, referenced as $name,
    // because the transformer can't read a quote or a backslash inside its own options.
    internal sealed class ChildDocuments
    {
        private const string ParameterPrefix = "solrcore.children";

        private readonly Query? _filter;
        private readonly int? _limit;

        public ChildDocuments(string fieldName, Query? filter, int? limit)
        {
            FieldName = fieldName;
            _filter = filter;
            _limit = limit;
        }

        public string FieldName { get; }

        public Query CreateTransformer(int index)
        {
            return new Transformer(GetParameterName(index), _limit);
        }

        public Query CreateFilterParameter(int index)
        {
            return new FilterParameter(GetParameterName(index), FieldName, _filter);
        }

        private static string GetParameterName(int index)
        {
            return ParameterPrefix + index.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class Transformer : Query
        {
            private readonly int? _limit;
            private readonly string _parameterName;

            public Transformer(string parameterName, int? limit)
            {
                _parameterName = parameterName;
                _limit = limit;
            }

            // Solr 8 returns only 10 children unless a limit is given, and -1 means every child on every version.
            public override string Render(Builder builder)
            {
                var limit = (_limit ?? -1).ToString(CultureInfo.InvariantCulture);
                return $"[child childFilter=${_parameterName} limit={limit}]";
            }
        }

        private sealed class FilterParameter : Query
        {
            private readonly string _fieldName;
            private readonly Query? _filter;
            private readonly string _parameterName;

            public FilterParameter(string parameterName, string fieldName, Query? filter)
            {
                _parameterName = parameterName;
                _fieldName = fieldName;
                _filter = filter;
            }

            // _nest_path_ keeps other nested properties out. Quoting the path avoids escaping its slash, which Solr reads as the start of a regex.
            public override string Render(Builder builder)
            {
                var path = $"_nest_path_:\"/{_fieldName}\"";
                if (_filter == null)
                {
                    return $"{_parameterName}={path}";
                }

                return $"{_parameterName}=+{path} +({_filter.Render(new Builder(builder.Translations))})";
            }
        }
    }
}
