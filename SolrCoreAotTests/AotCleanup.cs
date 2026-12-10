namespace SolrCoreAotTests
{
    using SolrCore.Models;

    // AotProduct is only ever soft deleted, so this deletes a run's products and their parts for good.
    public class AotCleanup : ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("parts")]
        public List<AotPart>? Parts { get; set; }
    }
}
