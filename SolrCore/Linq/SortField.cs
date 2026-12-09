namespace SolrCore.Linq
{
    using System.Linq.Expressions;
    using SolrCore.QueryBuilder;

    internal readonly record struct SortField(string FieldName, SortDirection Direction, bool CanBeMissing = false)
    {
        private const string IdField = "id";

        public static SortField Create(LambdaExpression field, SortDirection direction)
        {
            var fieldName = FieldPath.GetFieldName(field);
            return new SortField(fieldName, direction, CanBeMissing: fieldName != IdField && FieldPath.CanBeNull(field));
        }
    }
}
