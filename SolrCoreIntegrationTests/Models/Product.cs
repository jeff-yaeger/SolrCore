namespace SolrCoreIntegrationTests.Models
{
    using SolrCore.Models;

    public class Product : SolrEntity<Product>, ISolrDocument<string>, ISolrSoftDelete
    {
        static Product()
        {
            SetStandardDefaults();
        }

        [SolrFieldName("id")]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [SolrFieldName("tag_s")]
        public string Tag { get; set; } = string.Empty;

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("price_d")]
        public double? Price { get; set; }

        [SolrFieldName("quantity_i")]
        public int? Quantity { get; set; }

        [SolrFieldName("createdDate_dt")]
        public DateTime CreatedDate { get; set; }

        [SolrFieldName("active_b")]
        public bool Active { get; set; }

        [SolrFieldName("description_t")]
        public string? Description { get; set; }

        [SolrFieldName("embedding_v3")]
        public float[]? Embedding { get; set; }

        [SolrFieldName("tags_ss")]
        public List<string>? Tags { get; set; }

        [SolrFieldName("parts")]
        public List<Part>? Parts { get; set; }
    }
}
