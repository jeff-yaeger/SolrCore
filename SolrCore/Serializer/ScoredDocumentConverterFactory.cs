namespace SolrCore.Serializer
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Models;

    // Solr returns the score as one more field on each document, so it's read off before the rest becomes the document.
    internal sealed class ScoredDocumentConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert)
        {
            return typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(ScoredDocument<>);
        }

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            var documentType = typeToConvert.GetGenericArguments()[0];
            return (JsonConverter)Activator.CreateInstance(typeof(ScoredDocumentConverter<>).MakeGenericType(documentType))!;
        }

        private sealed class ScoredDocumentConverter<T> : JsonConverter<ScoredDocument<T>>
        {
            private const string ScoreProperty = "score";
            private const string DocumentProperty = "document";

            public override ScoredDocument<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                using var json = JsonDocument.ParseValue(ref reader);
                var score = json.RootElement.TryGetProperty(ScoreProperty, out var scoreValue) ? scoreValue.GetDouble() : 0;
                var document = json.RootElement.Deserialize<T>(options) ?? throw new JsonException("Solr returned an empty document.");
                return new ScoredDocument<T>(document, score);
            }

            public override void Write(Utf8JsonWriter writer, ScoredDocument<T> value, JsonSerializerOptions options)
            {
                writer.WriteStartObject();
                writer.WritePropertyName(DocumentProperty);
                JsonSerializer.Serialize(writer, value.Document, options);
                writer.WriteNumber(ScoreProperty, value.Score);
                writer.WriteEndObject();
            }
        }
    }
}
