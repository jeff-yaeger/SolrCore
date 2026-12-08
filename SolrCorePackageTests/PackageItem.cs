namespace SolrCorePackageTests
{
    using EntityModels;
    using SolrCore.Models;

    public class PackageItem : SolrEntity<PackageItem>, ISolrDocument<string>, IOnAdd<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [SolrFieldName("name_s")]
        public string? Name { get; set; }

        [SolrFieldName("price_d")]
        public double? Price { get; set; }

        [SolrFieldName("createdBy_s")]
        public string? CreatedBy { get; set; }

        public void OnAdd(string userId, params object[] objects)
        {
            CreatedBy = userId;
        }
    }

    public class PackageItemPriceUpdate : SolrEntity<PackageItemPriceUpdate>, ISolrDocument<string>
    {
        [SolrFieldName("id")]
        public string Id { get; set; } = string.Empty;

        [SolrFieldName("price_d")]
        public IUpdate? Price { get; set; }
    }
}
