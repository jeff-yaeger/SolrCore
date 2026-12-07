namespace SolrCore.QueryBuilder
{
    public class Sort : Query
    {
        private readonly string _name;
        private readonly string _sortOrder;

        public Sort(string name, SortDirection direction = SortDirection.Asc)
        {
            _name = name;
            _sortOrder = direction == SortDirection.Desc ? "desc" : "asc";
        }

        public override string Render(Builder dto)
        {
            return $"sort={GetFieldName(_name, dto.Translations)} {_sortOrder}";
        }
    }
}
