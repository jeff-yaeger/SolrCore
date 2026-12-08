namespace SolrCore.Facets
{
    public sealed record FacetBucket(string Value, long Count)
    {
        public FacetResults Facets { get; init; } = FacetResults.Empty;
    }
}
