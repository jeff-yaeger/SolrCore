namespace SolrCoreTests.Models
{
    using SolrCore.Models;

    public class SoftDeleteItemUpdate : ISolrDocument<string>, ISolrDeleteAsUpdate
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("active_b")]
        public IUpdate? Active { get; set; }

        [SolrFieldName("lastUpdatedUserId_s")]
        public IUpdate? LastUpdatedUserId { get; set; }
    }
}
