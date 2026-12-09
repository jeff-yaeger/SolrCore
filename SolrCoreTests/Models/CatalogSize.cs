namespace SolrCoreTests.Models
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    [JsonConverter(typeof(KebabCaseEnumConverter))]
    public enum CatalogSize
    {
        Small = 1,
        ExtraLarge = 2
    }

    // The generic converter is the one Native AOT supports, so the tests that read through a JSON context use it.
    public class KebabCaseEnumConverter : JsonStringEnumConverter<CatalogSize>
    {
        public KebabCaseEnumConverter() : base(JsonNamingPolicy.KebabCaseLower)
        {
        }
    }
}
