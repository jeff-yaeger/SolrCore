namespace SolrCore.Serializer
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Linq;

    // Reads nested documents however Solr sends them. The [child] transformer sends a single child as an object instead of a list with one item,
    // and the [subquery] transformer sends the children inside a search result: { "numFound": 2, "docs": [...] }.
    internal sealed class ChildListConverter<TList, TChild> : JsonConverter<TList>
    {
        private const string CountProperty = "numFound";
        private const string DocumentsProperty = "docs";

        public override TList? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                return JsonSerializer.Deserialize<TList>(ref reader, options);
            }

            using var document = JsonDocument.ParseValue(ref reader);
            var value = document.RootElement;
            if (value.TryGetProperty(CountProperty, out _) && value.TryGetProperty(DocumentsProperty, out var documents) && documents.ValueKind == JsonValueKind.Array)
            {
                // [child] leaves the property out when no child matches, so an empty search result reads as null too.
                return documents.GetArrayLength() == 0 ? default : documents.Deserialize<TList>(options);
            }

            var child = value.Deserialize<TChild>(options);
            return JsonSerializer.SerializeToElement(new[] { child }, options).Deserialize<TList>(options);
        }

        public override void Write(Utf8JsonWriter writer, TList value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value, options);
        }
    }

    internal static class ChildListConverter
    {
        public static JsonConverter? CreateFor(Type propertyType)
        {
            var childType = GetChildType(propertyType);
            return childType == null
                ? null
                : (JsonConverter?)Activator.CreateInstance(typeof(ChildListConverter<,>).MakeGenericType(propertyType, childType));
        }

        // Only lists of documents: lists of values like strings or numbers always come back from Solr as arrays.
        private static Type? GetChildType(Type propertyType)
        {
            if (propertyType == typeof(string) || typeof(IDictionary).IsAssignableFrom(propertyType) || FieldPath.IsValueOrValues(propertyType))
            {
                return null;
            }

            var childType = propertyType.IsArray
                ? propertyType.GetElementType()
                : propertyType.GetInterfaces().Append(propertyType).FirstOrDefault(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
            return childType != null && childType.IsClass && childType != typeof(string) && childType != typeof(object) ? childType : null;
        }
    }
}
