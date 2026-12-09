namespace SolrCore.Serializer
{
    using System.Linq;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;
    using Models;

    /// <summary>
    /// The default <see cref="ISolrSerializer"/>, built on System.Text.Json. It uses <see cref="Models.SolrFieldNameAttribute"/> names, leaves out null values,
    /// writes dates the way Solr reads them, and reads property names without regard to case.
    /// </summary>
    public class SolrSerializer : ISolrSerializer
    {
        private readonly JsonSerializerOptions _options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNameCaseInsensitive = true,
            Converters = { new SolrUpdateConverter(), new SolrDateTimeConverter() },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver
            {
                Modifiers = { ChangeToSolrName }
            }
        };

        /// <inheritdoc />
        public string Serialize<TValue>(TValue value)
        {
            return JsonSerializer.Serialize(value, _options);
        }

        /// <inheritdoc />
        public TValue? Deserialize<TValue>(string json)
        {
            return JsonSerializer.Deserialize<TValue>(json, _options);
        }

        private static void ChangeToSolrName(JsonTypeInfo typeInfo)
        {
            foreach (var propertyInfo in typeInfo.Properties)
            {
                if (propertyInfo.AttributeProvider?.GetCustomAttributes(typeof(SolrFieldNameAttribute), true).FirstOrDefault() is SolrFieldNameAttribute attribute)
                {
                    propertyInfo.Name = attribute.Name;
                }
            }
        }
    }
}
