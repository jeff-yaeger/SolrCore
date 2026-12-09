namespace SolrCoreAotTests
{
    using SolrCore.Models;

    public class AotProductPriceUpdate
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("price_d")]
        public IUpdate? Price { get; set; }
    }
}
