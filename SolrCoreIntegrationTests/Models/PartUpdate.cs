namespace SolrCoreIntegrationTests.Models
{
    using SolrCore.Models;

    public class PartUpdate : ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("_root_")]
        public string? ParentId { get; set; }

        [SolrFieldName("price_d")]
        public IUpdate? Price { get; set; }
    }
}
