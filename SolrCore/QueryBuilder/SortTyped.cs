namespace SolrCore.QueryBuilder
{
    using System.Diagnostics.CodeAnalysis;
    using Models;
    using SolrCore.Linq;

    /// <summary>The order of the results, with a property name of <typeparamref name="T"/> changed to its Solr field name.</summary>
    /// <typeparam name="T">The document class.</typeparam>
    public class Sort<[DynamicallyAccessedMembers(DocumentMembers.Document)] T> : Query, IChildSort where T : SolrEntity<T>
    {
        private readonly SortDirection _direction;
        private readonly string _name;
        private readonly string _sortOrder;

        /// <summary>Creates the parameter.</summary>
        /// <param name="name">The property name, or the Solr field name.</param>
        /// <param name="direction">The direction to sort in.</param>
        public Sort(string name, SortDirection direction = SortDirection.Asc)
        {
            _name = GetFieldName(name, SolrEntity<T>.Translations);
            _direction = direction;
            _sortOrder = direction == SortDirection.Desc ? "desc" : "asc";
        }

        SortField IChildSort.GetSortField(Builder dto)
        {
            return SortField.ForChild(_name, _direction);
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"sort={_name} {_sortOrder}";
        }
    }
}
