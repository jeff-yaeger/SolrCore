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
    /// NaN and infinity are written and read as the strings Solr uses, such as <c>"NaN"</c>.
    /// </summary>
    public class SolrSerializer : ISolrSerializer
    {
        private readonly JsonSerializerOptions _options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new SolrUpdateConverter(), new SolrDateTimeConverter(), new SolrDateOnlyConverter() },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver
            {
                Modifiers = { ChangeToSolrName, ReadSingleChildAsList }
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

        private static void ReadSingleChildAsList(JsonTypeInfo typeInfo)
        {
            foreach (var propertyInfo in typeInfo.Properties.Where(property => property.CustomConverter == null))
            {
                propertyInfo.CustomConverter = SingleChildListConverter.CreateFor(propertyInfo.PropertyType);
            }
        }
    }
}
