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

    public class KebabCaseEnumConverter : JsonStringEnumConverter
    {
        public KebabCaseEnumConverter() : base(JsonNamingPolicy.KebabCaseLower)
        {
        }
    }
}
