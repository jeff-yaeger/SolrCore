namespace SolrCoreAotTests
{
    using SolrCore.Models;

    public class AotPart
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("price_d")]
        public double Price { get; set; }
    }
}
