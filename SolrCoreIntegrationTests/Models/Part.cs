namespace SolrCoreIntegrationTests.Models
{
    using SolrCore.Models;

    public class Part : SolrEntity<Part>, ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("price_d")]
        public double? Price { get; set; }
    }
}
