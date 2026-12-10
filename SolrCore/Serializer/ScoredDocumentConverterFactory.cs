namespace SolrCore.Serializer
{
    using System;
    using System.Collections.Concurrent;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;
    using Models;

    /// <summary>
    /// Reads a document and its relevance score into <see cref="ScoredDocument{T}"/>. Solr returns the score as one more field on each document,
    /// so it's read off before the rest becomes the document. It's public so a JsonSerializerContext in the app, made for Native AOT, can use it.
    /// </summary>
    public sealed class ScoredDocumentConverterFactory : JsonConverterFactory
    {
        // Native AOT can't make a generic converter at run time, so each repository makes the one for its own document type when it's created.
        private static readonly ConcurrentDictionary<Type, JsonConverter> PreparedConverters = new();

        /// <inheritdoc />
        public override bool CanConvert(Type typeToConvert)
        {
            return typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(ScoredDocument<>);
        }

        /// <inheritdoc />
        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            if (PreparedConverters.TryGetValue(typeToConvert, out var converter))
            {
                return converter;
            }

            if (!RuntimeFeature.IsDynamicCodeSupported)
            {
                throw new NotSupportedException($"SolrCore can't read {typeToConvert.Name} with Native AOT. Only the repository's own document type can be read with scores, as ToScoredListAsync does.");
            }

            return CreateAtRunTime(typeToConvert);
        }

        internal static void Prepare<T>()
        {
            PreparedConverters.TryAdd(typeof(ScoredDocument<T>), new ScoredDocumentConverter<T>());
        }

        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only called when RuntimeFeature.IsDynamicCodeSupported is true, which the .NET 8 analyzer doesn't recognize as a guard.")]
        private static JsonConverter CreateAtRunTime(Type typeToConvert)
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
                var document = json.RootElement.Deserialize(GetDocumentTypeInfo(options)) ?? throw new JsonException("Solr returned an empty document.");
                return new ScoredDocument<T>(document, score);
            }

            public override void Write(Utf8JsonWriter writer, ScoredDocument<T> value, JsonSerializerOptions options)
            {
                writer.WriteStartObject();
                writer.WritePropertyName(DocumentProperty);
                JsonSerializer.Serialize(writer, value.Document, GetDocumentTypeInfo(options));
                writer.WriteNumber(ScoreProperty, value.Score);
                writer.WriteEndObject();
            }

            private static JsonTypeInfo<T> GetDocumentTypeInfo(JsonSerializerOptions options)
            {
                return (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
            }
        }
    }
}
