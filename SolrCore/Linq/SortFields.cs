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
            var clauses = _fields.Select(field => $"{field.FieldName} {(field.Direction == SortDirection.Desc ? "desc" : "asc")}");
            return $"sort={string.Join(",", clauses)}";
        }
    }
}
