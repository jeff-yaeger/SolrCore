namespace SolrCore.SpellChecking
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Serializer;

    /// <summary>What Solr's spell check found in the text a search asked it to check.</summary>
    [JsonConverter(typeof(SpellCheckResultsConverter))]
    public sealed class SpellCheckResults
    {
        /// <summary>Creates empty results.</summary>
        public SpellCheckResults()
            : this(Array.Empty<SpellingSuggestion>(), Array.Empty<SpellingCorrection>())
        {
        }

        internal SpellCheckResults(IReadOnlyList<SpellingSuggestion> suggestions, IReadOnlyList<SpellingCorrection> corrections)
        {
            Suggestions = suggestions;
            Corrections = corrections;
        }

        /// <summary>
        /// The corrected versions of the whole text, best first. Each one finds a document with every word, in the spell check's fields and with the search's filters.
        /// Empty when nothing is misspelled, or when no document has every word.
        /// </summary>
        public IReadOnlyList<SpellingCorrection> Corrections { get; }

        /// <summary>Each misspelled word, in the order it appears in the text, with the words that could replace it.</summary>
        public IReadOnlyList<SpellingSuggestion> Suggestions { get; }
    }
}
