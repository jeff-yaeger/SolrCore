namespace SolrCore.Linq
{
    using SolrCore.QueryBuilder;

    internal readonly record struct SortField(string FieldName, SortDirection Direction, bool CanBeMissing = false);
}
