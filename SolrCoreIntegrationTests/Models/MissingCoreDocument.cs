namespace SolrCoreIntegrationTests.Models
{
    using SolrCore.Models;

    public class MissingCoreDocument : SolrEntity<MissingCoreDocument>, ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = Guid.NewGuid().ToString();
    }
}
