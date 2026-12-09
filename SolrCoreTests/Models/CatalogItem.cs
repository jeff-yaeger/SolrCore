namespace SolrCoreTests.Models
{
    using System.Text.Json.Serialization;
    using SolrCore.Models;

    public class CatalogItem : SolrEntity<CatalogItem>, ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("price_d")]
        public double? Price { get; set; }

        [SolrFieldName("quantity_i")]
        public int? Quantity { get; set; }

        [SolrFieldName("active_b")]
        public bool Active { get; set; }

        [SolrFieldName("created_dt")]
        public DateTime Created { get; set; }

        [SolrFieldName("status_i")]
        public CatalogStatus Status { get; set; }

        [SolrFieldName("statusName_s")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public CatalogStatus? StatusName { get; set; }

        [SolrFieldName("size_s")]
        public CatalogSize Size { get; set; }

        [SolrFieldName("sizes_ss")]
        public List<CatalogSize>? Sizes { get; set; }

        [SolrFieldName("tags_ss")]
        public List<string>? Tags { get; set; }

        public string? Description { get; set; }

        [SolrFieldName("parts")]
        public List<CatalogPart>? Parts { get; set; }

        [SolrFieldName("accessories")]
        public List<CatalogPart>? Accessories { get; set; }
    }
}
