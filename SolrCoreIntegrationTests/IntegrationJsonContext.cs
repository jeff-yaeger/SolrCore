#if NET9_0_OR_GREATER
namespace SolrCoreIntegrationTests
{
    using System.Text.Json.Serialization;
    using Models;
    using SolrCore.Models;

    // The fixtures that take a useJsonContext argument read and write through this context instead of reflection, against a real Solr.
    [JsonSerializable(typeof(ProductUpdate))]
    [JsonSerializable(typeof(RandomAtomicUpdateTests.RandomUpdate))]
    [JsonSerializable(typeof(SolrResponse<Product>))]
    [JsonSerializable(typeof(SolrResponse<ScoredDocument<Product>>))]
    [JsonSerializable(typeof(SolrResponse<TypeRoundTripTests.TypeSample>))]
    internal partial class IntegrationJsonContext : JsonSerializerContext
    {
    }
}
#endif
