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

        // QueryBuilder's Sort has only a field name, not a type that says whether the value can be missing. Sorting on exists() first
        // puts missing values where C# puts null, and changes nothing for a field every child has.
        public static SortField ForChild(string fieldName, SortDirection direction)
        {
            return new SortField(fieldName, direction, CanBeMissing: fieldName != IdField);
        }
    }
}
