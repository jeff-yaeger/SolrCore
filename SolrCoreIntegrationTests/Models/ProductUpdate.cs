namespace SolrCoreIntegrationTests.Models
{
    using SolrCore.Models;

    public class ProductUpdate : ISolrDocument<string>, ISolrDeleteAsUpdate
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("name_s")]
        public IUpdate? Name { get; set; }

        [SolrFieldName("quantity_i")]
        public IUpdate? Quantity { get; set; }

        [SolrFieldName("active_b")]
        public IUpdate? Active { get; set; }

        [SolrFieldName("parts")]
        public IUpdate? Parts { get; set; }
    }
}
