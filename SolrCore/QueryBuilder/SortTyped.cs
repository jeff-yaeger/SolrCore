namespace SolrCore.QueryBuilder
{
    using Models;

    public class Sort<T> : Query where T : SolrEntity<T>
    {
        private readonly string _name;
        private readonly string _sortOrder;

        public Sort(string name, SortDirection direction = SortDirection.Asc)
        {
            _name = GetFieldName(name, SolrEntity<T>.Translations);
            _sortOrder = direction == SortDirection.Desc ? "desc" : "asc";
        }

        public override string Render(Builder dto)
        {
            return $"sort={_name} {_sortOrder}";
        }
    }
}
