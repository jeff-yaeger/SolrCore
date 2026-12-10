namespace SolrCore.QueryBuilder
{
    using SolrCore.Linq;

    /// <summary>The order of the results, Solr's <c>sort</c> parameter.</summary>
    public class Sort : Query, IChildSort
    {
        private readonly SortDirection _direction;
        private readonly string _name;
        private readonly string _sortOrder;

        /// <summary>Creates the parameter.</summary>
        /// <param name="name">The property name, or the Solr field name.</param>
        /// <param name="direction">The direction to sort in.</param>
        public Sort(string name, SortDirection direction = SortDirection.Asc)
        {
            _name = name;
            _direction = direction;
            _sortOrder = direction == SortDirection.Desc ? "desc" : "asc";
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"sort={GetFieldName(_name, dto.Translations)} {_sortOrder}";
        }

        SortField IChildSort.GetSortField(Builder dto)
        {
            return SortField.ForChild(GetFieldName(_name, dto.Translations), _direction);
        }
    }
}
