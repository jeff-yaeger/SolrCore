namespace SolrCoreTests.Models
{
    using SolrCore.Models;

    public class PlainItem : SolrEntity<PlainItem>, ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("name_s")]
        public string? Name { get; set; }
    }
}
