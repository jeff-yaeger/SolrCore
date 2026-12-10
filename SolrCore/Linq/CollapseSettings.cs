namespace SolrCore.Linq
{
    using SolrCore.QueryBuilder;

    internal readonly record struct CollapseSettings(string FieldName, CollapseMissing Missing, int IncludeCollapsed);
}
