namespace SolrCore.QueryBuilder
{
    using SolrCore.Linq;

    // Lets a Child read the field and direction of a Sort placed inside it, to sort its nested documents.
    internal interface IChildSort
    {
        SortField GetSortField(Builder dto);
    }
}
