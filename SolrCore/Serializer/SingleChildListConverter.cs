namespace SolrCore.Serializer
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Linq;

    // Solr's [child] transformer sends a single nested document as an object instead of a list with one item.
    internal sealed class SingleChildListConverter<TList, TChild> : JsonConverter<TList>
    {
        public override TList? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                return JsonSerializer.Deserialize<TList>(ref reader, options);
            }

            var child = JsonSerializer.Deserialize<TChild>(ref reader, options);
            return JsonSerializer.SerializeToElement(new[] { child }, options).Deserialize<TList>(options);
        }

        public override void Write(Utf8JsonWriter writer, TList value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value, options);
        }
    }

    internal static class SingleChildListConverter
    {
        public static JsonConverter? CreateFor(Type propertyType)
        {
            var childType = GetChildType(propertyType);
            return childType == null
                ? null
                : (JsonConverter?)Activator.CreateInstance(typeof(SingleChildListConverter<,>).MakeGenericType(propertyType, childType));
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
