namespace SolrCore.Serializer
{
    using System;
    using System.Collections;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Linq;

    // Reads nested documents however Solr sends them. The [child] transformer sends a single child as an object instead of a list with one item,
    // and the [subquery] transformer sends the children inside a search result: { "numFound": 2, "docs": [...] }.
    // It's a converter for object, which System.Text.Json casts to the property's type, so Native AOT never has to make a generic converter at run time.
    internal sealed class ChildListConverter : JsonConverter<object>
    {
        private const string CountProperty = "numFound";
        private const string DocumentsProperty = "docs";
        private const string EmptyList = "[]";
        private readonly Type _listType;

        private ChildListConverter(Type listType)
        {
            _listType = listType;
        }

        public override bool CanConvert(Type typeToConvert)
        {
            return typeToConvert == _listType;
        }

        public override object? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var listTypeInfo = options.GetTypeInfo(_listType);
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                return JsonSerializer.Deserialize(ref reader, listTypeInfo);
            }

            using var document = JsonDocument.ParseValue(ref reader);
            var value = document.RootElement;
            if (value.TryGetProperty(CountProperty, out _) && value.TryGetProperty(DocumentsProperty, out var documents) && documents.ValueKind == JsonValueKind.Array)
            {
                // [child] leaves the property out when no child matches, so an empty search result reads as null too.
                // A list that's a struct can't be null, so it reads as empty.
                if (documents.GetArrayLength() == 0)
                {
                    return _listType.IsValueType ? JsonSerializer.Deserialize(EmptyList, listTypeInfo) : null;
                }

                return documents.Deserialize(listTypeInfo);
            }

            return JsonSerializer.Deserialize($"[{value.GetRawText()}]", listTypeInfo);
        }

        public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value, options.GetTypeInfo(_listType));
        }

        public static JsonConverter? CreateFor(Type propertyType)
        {
            return IsChildList(propertyType) ? new ChildListConverter(propertyType) : null;
        }

        // Only lists of documents: lists of values like strings or numbers always come back from Solr as arrays.
        private static bool IsChildList(Type propertyType)
        {
            if (propertyType == typeof(string) || typeof(IDictionary).IsAssignableFrom(propertyType) || FieldPath.IsValueOrValues(propertyType))
            {
                return false;
            }

            var childType = FieldPath.GetElementType(propertyType);
            return childType != null && childType.IsClass && childType != typeof(string) && childType != typeof(object);
        }
    }
}
