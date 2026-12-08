namespace SolrCoreIntegrationTests.Models
{
    using SolrCore.Models;

    public class Ticket : SolrEntity<Ticket>, ISolrId<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("tag_s")]
        public string Tag { get; set; } = string.Empty;

        public void NewId()
        {
            Id = Guid.NewGuid().ToString();
        }
    }
}
