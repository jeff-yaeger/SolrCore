namespace SolrCore.Linq
{
    using System.Collections.Generic;
    using System.Linq;
    using SolrCore.QueryBuilder;

    internal sealed class SortFields : Query
    {
        private readonly IReadOnlyList<SortField> _fields;

        public SortFields(IReadOnlyList<SortField> fields)
        {
            _fields = fields;
        }

        public override string Render(Builder builder)
        {
            return $"sort={string.Join(",", _fields.SelectMany(Clauses))}";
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
