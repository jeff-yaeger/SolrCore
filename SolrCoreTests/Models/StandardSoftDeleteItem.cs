namespace SolrCoreTests.Models
{
    using SolrCore.Models;

    public class StandardSoftDeleteItem : SolrEntity<StandardSoftDeleteItem>, ISolrDocument<string>, ISolrSoftDelete
    {
        static StandardSoftDeleteItem()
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
