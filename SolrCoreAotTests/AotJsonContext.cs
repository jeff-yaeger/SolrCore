namespace SolrCoreAotTests
{
    using System.Text.Json.Serialization;
    using SolrCore.Models;

    // UseStringEnumConverter saves AotSize by name, without a converter on the property.
    [JsonSourceGenerationOptions(UseStringEnumConverter = true)]
    [JsonSerializable(typeof(SolrResponse<AotProduct>))]
    [JsonSerializable(typeof(SolrResponse<ScoredDocument<AotProduct>>))]
    [JsonSerializable(typeof(AotProductPriceUpdate))]
    internal partial class AotJsonContext : JsonSerializerContext
    {
    }
}
