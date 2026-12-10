namespace SolrCore.Repository
{
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using Linq;

    internal static class NestedDocuments<[DynamicallyAccessedMembers(DocumentMembers.Document)] TDocument>
    {
        public static readonly bool CanExist = typeof(TDocument).GetProperties().Any(property => property.CanRead && !FieldPath.IsValueOrValues(property.PropertyType));
    }
}
