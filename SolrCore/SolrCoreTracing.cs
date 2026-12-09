namespace SolrCore
{
    /// <summary>
    /// The name SolrCore traces under. Each request to Solr is an <see cref="System.Diagnostics.Activity"/> of kind Client, named like
    /// <c>select items</c> or <c>update items</c>, with the OpenTelemetry database tags. Query text isn't recorded, because it can hold user data.
    /// </summary>
    public static class SolrCoreTracing
    {
        /// <summary>The ActivitySource name. Pass it to OpenTelemetry's <c>AddSource</c> to record a span for each request to Solr.</summary>
        public const string ActivitySourceName = "SolrCore";
    }
}
