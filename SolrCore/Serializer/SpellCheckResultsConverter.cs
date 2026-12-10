namespace SolrCore.Serializer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Query;
    using SpellChecking;

    /// <summary>Reads the spell check results Solr returns into <see cref="SpellCheckResults"/> and writes them back. It's public so a JsonSerializerContext in the app, made for Native AOT, can use it.</summary>
    public sealed class SpellCheckResultsConverter : JsonConverter<SpellCheckResults>
    {
        private const string AlternativesProperty = "suggestion";
        private const string AlternativeWordProperty = "word";
        private const string CollationName = "collation";
        private const string CollationsProperty = "collations";
        private const string CorrectedTextProperty = "collationQuery";
        private const string HitsProperty = "hits";
        private const string NumFoundProperty = "numFound";
        private const string SuggestionsProperty = "suggestions";

        /// <inheritdoc />
        public override SpellCheckResults Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var results = document.RootElement;
            var suggestions = results.TryGetProperty(SuggestionsProperty, out var suggestionList)
                ? ReadNamedList(suggestionList).Where(entry => entry.Value.ValueKind == JsonValueKind.Object).Select(ReadSuggestion).ToArray()
                : Array.Empty<SpellingSuggestion>();
            var corrections = results.TryGetProperty(CollationsProperty, out var collationList)
                ? ReadNamedList(collationList).Where(entry => entry.Value.ValueKind == JsonValueKind.Object).Select(entry => ReadCorrection(entry.Value)).ToArray()
                : Array.Empty<SpellingCorrection>();
            return new SpellCheckResults(suggestions, corrections);
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, SpellCheckResults value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteStartArray(SuggestionsProperty);
            foreach (var suggestion in value.Suggestions)
            {
                writer.WriteStringValue(suggestion.Word);
                writer.WriteStartObject();
                writer.WriteNumber(NumFoundProperty, suggestion.Alternatives.Count);
                writer.WriteStartArray(AlternativesProperty);
                foreach (var alternative in suggestion.Alternatives)
                {
                    writer.WriteStringValue(alternative);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray(CollationsProperty);
            foreach (var correction in value.Corrections)
            {
                writer.WriteStringValue(CollationName);
                writer.WriteStartObject();
                writer.WriteString(CorrectedTextProperty, QueryValue.EscapeWords(correction.Text));
                writer.WriteNumber(HitsProperty, correction.Hits);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        // Solr writes these lists as [name, value, name, value], unless json.nl=map in the handler's settings turns them into objects.
        private static IEnumerable<KeyValuePair<string, JsonElement>> ReadNamedList(JsonElement list)
        {
            if (list.ValueKind == JsonValueKind.Object)
            {
                return list.EnumerateObject().Select(property => new KeyValuePair<string, JsonElement>(property.Name, property.Value)).ToArray();
            }

            var items = list.EnumerateArray().ToArray();
            return Enumerable.Range(0, items.Length / 2)
                .Select(index => new KeyValuePair<string, JsonElement>(items[index * 2].GetString() ?? string.Empty, items[(index * 2) + 1]))
                .ToArray();
        }

        private static SpellingSuggestion ReadSuggestion(KeyValuePair<string, JsonElement> entry)
        {
            var alternatives = entry.Value.TryGetProperty(AlternativesProperty, out var alternativeList)
                ? alternativeList.EnumerateArray().Select(ReadAlternative).ToArray()
                : Array.Empty<string>();
            return new SpellingSuggestion(entry.Key, alternatives);
        }

        // With spellcheck.extendedResults, which a handler's settings can turn on, each alternative is an object with the word and how often it appears.
        private static string ReadAlternative(JsonElement alternative)
        {
            if (alternative.ValueKind == JsonValueKind.Object)
            {
                return alternative.GetProperty(AlternativeWordProperty).GetString() ?? string.Empty;
            }

            return alternative.GetString() ?? string.Empty;
        }

        // SolrCore sends the text escaped, so Solr's corrections come back with the backslashes, which the user never typed.
        private static SpellingCorrection ReadCorrection(JsonElement collation)
        {
            var text = QueryValue.Unescape(collation.GetProperty(CorrectedTextProperty).GetString() ?? string.Empty);
            var hits = collation.TryGetProperty(HitsProperty, out var hitCount) ? hitCount.GetInt64() : 0;
            return new SpellingCorrection(text, hits);
        }
    }
}
