namespace SolrCore.Linq
{
    using System.Collections.Generic;
    using System.Linq;
    using SolrCore.QueryBuilder;

    internal sealed class SortFields : Query
    {
        private const string SortParameter = "sort";

        private readonly IReadOnlyList<SortField> _fields;
        private readonly string _parameterName;
        private readonly string? _lastClause;

        public SortFields(IReadOnlyList<SortField> fields, string parameterName = SortParameter, string? lastClause = null)
        {
            _fields = fields;
            _parameterName = parameterName;
            _lastClause = lastClause;
        }

        public override string Render(Builder builder)
        {
            var clauses = _fields.SelectMany(Clauses);
            if (_lastClause != null)
            {
                clauses = clauses.Append(_lastClause);
            }

            return $"{_parameterName}={string.Join(",", clauses)}";
        }

        public static string RenderClauses(IEnumerable<SortField> fields)
        {
            return string.Join(",", fields.SelectMany(Clauses));
        }

        // Solr sorts a missing number as 0 and a missing string last, but C# puts null first, so sort on whether the field exists before its value.
        private static IEnumerable<string> Clauses(SortField field)
        {
            var direction = field.Direction == SortDirection.Desc ? "desc" : "asc";
            if (field.CanBeMissing)
            {
                yield return $"exists({field.FieldName}) {direction}";
            }

            yield return $"{field.FieldName} {direction}";
        }
    }
}
