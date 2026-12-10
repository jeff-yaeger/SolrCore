namespace SolrCoreTests.Models
{
    using SolrCore.Models;

    public class StatusSample : SolrEntity<StatusSample>, ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("status_s")]
        public CatalogStatus Status { get; set; }

        [SolrFieldName("maybeStatus_s")]
        public CatalogStatus? MaybeStatus { get; set; }

        [SolrFieldName("statuses_ss")]
        public List<CatalogStatus>? Statuses { get; set; }

        [SolrFieldName("count_i")]
        public int Count { get; set; }

        public string? Notes { get; set; }
    }
}
