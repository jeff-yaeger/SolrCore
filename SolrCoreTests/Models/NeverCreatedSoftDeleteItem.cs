namespace SolrCoreTests.Models
{
    using SolrCore.Models;

    public class NeverCreatedSoftDeleteItem : SolrEntity<NeverCreatedSoftDeleteItem>, ISolrDocument<string>, ISolrSoftDelete
    {
        static NeverCreatedSoftDeleteItem()
        {
            SetStandardDefaults();
        }

        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("active_b")]
        public bool Active { get; set; }
    }
}
