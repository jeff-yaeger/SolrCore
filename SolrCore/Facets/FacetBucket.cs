namespace SolrCore.Facets
{
    /// <summary>One value of a terms or range facet, with how many documents have it.</summary>
    /// <param name="Value">The field value, or the start of the range. Dates are in Solr's format.</param>
    /// <param name="Count">How many matching documents have the value.</param>
    public sealed record FacetBucket(string Value, long Count)
    {
        /// <summary>The results of the facet's <see cref="Facet.SubFacets"/> for this bucket.</summary>
        public FacetResults Facets { get; init; } = FacetResults.Empty;
    }
}
