namespace SolrCore
{
    using System.Diagnostics.CodeAnalysis;

    // What trimming for Native AOT has to keep on a document type: its properties, which hold the [SolrFieldName] names,
    // and for an entity also its static constructor, where default queries like soft delete are added.
    internal static class DocumentMembers
    {
        public const DynamicallyAccessedMemberTypes Document = DynamicallyAccessedMemberTypes.PublicProperties;
        public const DynamicallyAccessedMemberTypes Entity = DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicConstructors;
    }
}
