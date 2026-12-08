namespace SolrCoreIntegrationTests.Models
{
    using SolrCore.Models;

    public class Note : SolrEntity<Note>, ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [SolrFieldName("tag_s")]
        public string Tag { get; set; } = string.Empty;

        [SolrFieldName("text_s")]
        public string? Text { get; set; }

        [SolrFieldName("parts")]
        public List<Part>? Parts { get; set; }
    }
}
