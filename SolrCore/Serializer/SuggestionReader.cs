namespace SolrCore.Serializer
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Autocompletion;

    // The suggester's response is read straight from the JSON, so a JSON context for Native AOT doesn't have to list a type for it.
    internal static class SuggestionReader
    {
        private const string PayloadProperty = "payload";
        private const string SuggestionsProperty = "suggestions";
        private const string SuggestProperty = "suggest";
        private const string TermProperty = "term";
        private const string WeightProperty = "weight";

        // Solr lists the suggestions under each dictionary, then under the text. It returns one for each document, so documents with the same text
        // and payload come back more than once, and with more than one dictionary the same suggestion can come back from each. Only the first is kept.
        public static List<Suggestion> Read(string json)
        {
            using var document = JsonDocument.Parse(json);
            var suggestions = new List<Suggestion>();
            if (!document.RootElement.TryGetProperty(SuggestProperty, out var dictionaries))
            {
                return suggestions;
            }

            var results = SolrNamedList.Read(dictionaries).SelectMany(dictionary => SolrNamedList.Read(dictionary.Value)).Select(text => text.Value);
            foreach (var result in results)
            {
                if (!result.TryGetProperty(SuggestionsProperty, out var list) || list.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var suggestion in list.EnumerateArray().Select(ReadSuggestion))
                {
                    if (!suggestions.Any(existing => existing.Text == suggestion.Text && existing.Payload == suggestion.Payload))
                    {
                        suggestions.Add(suggestion);
                    }
                }
            }

            return suggestions;
        }

        private static Suggestion ReadSuggestion(JsonElement suggestion)
        {
            var text = suggestion.TryGetProperty(TermProperty, out var term) ? term.GetString() ?? string.Empty : string.Empty;
            var weight = suggestion.TryGetProperty(WeightProperty, out var weightValue) && weightValue.TryGetInt64(out var number) ? number : 0;
            var payload = suggestion.TryGetProperty(PayloadProperty, out var payloadValue) ? payloadValue.GetString() ?? string.Empty : string.Empty;
            return new Suggestion(text, weight, payload);
        }
    }
}
