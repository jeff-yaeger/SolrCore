#if NET9_0_OR_GREATER
namespace SolrCoreTests
{
    using System.Text.Json.Serialization;
    using Models;
    using SolrCore.Models;

    // The tests that take a useJsonContext argument run a second time through this context, the way an app published with Native AOT reads and writes.
    [JsonSerializable(typeof(Item))]
    [JsonSerializable(typeof(ItemUpdate))]
    [JsonSerializable(typeof(SoftDeleteItemUpdate))]
    [JsonSerializable(typeof(SolrResponse<CatalogItem>))]
    [JsonSerializable(typeof(SolrResponse<IdResponse<string>>))]
    [JsonSerializable(typeof(SolrResponse<Item>))]
    [JsonSerializable(typeof(SolrResponse<PlainItem>))]
    [JsonSerializable(typeof(SolrResponse<SolrSerializerTests.RecordSample>))]
    [JsonSerializable(typeof(SolrResponse<ScoredDocument<CatalogItem>>))]
    [JsonSerializable(typeof(SolrResponse<ScoredDocument<Item>>))]
    [JsonSerializable(typeof(SolrResponse<SoftDeleteItem>))]
    [JsonSerializable(typeof(SolrResponse<StandardSoftDeleteItem>))]
    [JsonSerializable(typeof(SolrSerializerTests.DateSample))]
    [JsonSerializable(typeof(SolrSerializerTests.NumberSample))]
    [JsonSerializable(typeof(SolrSerializerTests.ParentSample))]
    internal partial class TestJsonContext : JsonSerializerContext
    {
    }
}
#endif
