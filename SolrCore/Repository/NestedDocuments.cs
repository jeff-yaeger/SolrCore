namespace SolrCore.Repository
{
    using System.Linq;
    using Linq;

    internal static class NestedDocuments<TDocument>
    {
        public static readonly bool CanExist = typeof(TDocument).GetProperties().Any(property => property.CanRead && !FieldPath.IsValueOrValues(property.PropertyType));
    }
}
