namespace SolrCore.Serializer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Autocompletion;
    using QueryBuilder;

    /// <summary>
    /// Reads the field facets that an <see cref="Autocomplete"/> asks for into <see cref="CompletionResults"/>, and writes them back. Other field facets are left out.
    /// It's public so a JsonSerializerContext in the app, made for Native AOT, can use it.
    /// </summary>
    public sealed class CompletionResultsConverter : JsonConverter<CompletionResults>
    {
        private const string FieldFacetsProperty = "facet_fields";

        /// <inheritdoc />
        public override CompletionResults Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            if (!document.RootElement.TryGetProperty(FieldFacetsProperty, out var fieldFacets) || fieldFacets.ValueKind != JsonValueKind.Object)
            {
                return new CompletionResults();
            }

            var completions = new List<Completion>();
            foreach (var key in new[] { Autocomplete.StartKey, Autocomplete.WordKey })
            {
                if (!fieldFacets.TryGetProperty(key, out var values))
                {
                    continue;
                }

                // A value can start with the text and also have a later word that does, so the second part can repeat one from the first.
                // An entry without a name is the count of documents without a value, which facet.missing in a handler's defaults adds.
                var newValues = SolrNamedList.Read(values)
                    .Where(entry => entry.Key.Length > 0 && entry.Value.ValueKind == JsonValueKind.Number)
                    .Where(entry => completions.All(completion => completion.Text != entry.Key))
                    .Select(entry => new Completion(entry.Key, entry.Value.GetInt64()))
                    .ToArray();
                completions.AddRange(newValues);
            }

            return new CompletionResults(completions);
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, CompletionResults value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteStartObject(FieldFacetsProperty);
            writer.WriteStartArray(Autocomplete.StartKey);
            foreach (var completion in value)
            {
                writer.WriteStringValue(completion.Text);
                writer.WriteNumberValue(completion.Count);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
    }
}
