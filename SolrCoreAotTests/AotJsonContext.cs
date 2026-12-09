namespace SolrCoreAotTests
{
    using System.Text.Json.Serialization;
    using SolrCore.Models;

    [JsonSerializable(typeof(SolrResponse<AotProduct>))]
    [JsonSerializable(typeof(SolrResponse<ScoredDocument<AotProduct>>))]
    [JsonSerializable(typeof(AotProductPriceUpdate))]
    internal partial class AotJsonContext : JsonSerializerContext
    {
    }
}
