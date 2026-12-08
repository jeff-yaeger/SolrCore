namespace SolrCoreTests.Models
{
    using SolrCore.Models;

    public class CatalogPart
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("price_d")]
        public double? Price { get; set; }
    }
}
