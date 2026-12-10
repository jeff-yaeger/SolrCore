namespace SolrCoreAotTests
{
    using System.Text.Json.Serialization;
    using SolrCore.Models;

    public class AotProduct : SolrEntity<AotProduct>, ISolrDocument<string>, ISolrSoftDelete
    {
        static AotProduct()
        {
            SetStandardDefaults();
        }

        [SolrFieldName("id")]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [SolrFieldName("run_s")]
        public string? Run { get; set; }

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("description_t")]
        public string? Description { get; set; }

        [SolrFieldName("price_d")]
        public double Price { get; set; }

        [SolrFieldName("color_s")]
        [JsonConverter(typeof(JsonStringEnumConverter<AotColor>))]
        public AotColor Color { get; set; }

        [SolrFieldName("size_s")]
        public AotSize Size { get; set; }

        [SolrFieldName("created_dt")]
        public DateTime Created { get; set; }

        [SolrFieldName("tags_ss")]
        public List<string>? Tags { get; set; }

        [SolrFieldName("active_b")]
        public bool Active { get; set; }

        [SolrFieldName("parts")]
        public List<AotPart>? Parts { get; set; }
    }
}
