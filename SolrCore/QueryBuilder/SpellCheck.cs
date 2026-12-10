namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using SolrCore.Query;

    /// <summary>
    /// Checks the spelling of what the user typed, for a "did you mean" link. Read the results from <c>SpellCheck</c> on the response.
    /// Solr's spellcheck component has to be added to the core's /select handler first, as the README shows.
    /// </summary>
    public class SpellCheck : MultiParameterQuery
    {
        private const int LeastCorrectionTries = 10;

        private readonly int _corrections;
        private readonly string[] _fieldNames;
        private readonly int _suggestionsPerWord;
        private readonly string _text;

        /// <summary>Creates the spell check.</summary>
        /// <param name="text">What the user typed, read as plain words: a minus, quotes or field:value have no special meaning. Empty text checks nothing.</param>
        /// <param name="fieldNames">
        /// The fields the text is searched in, as property names or Solr field names. Solr runs each corrected text against them, with the search's filters,
        /// and only returns the corrections that find a document with every word.
        /// </param>
        /// <param name="corrections">The most corrected versions of the whole text to return. Solr tries at least 10 before it gives up.</param>
        /// <param name="suggestionsPerWord">The most suggestions to return for each misspelled word.</param>
        /// <exception cref="ArgumentException">There are no field names, or one is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="corrections"/> or <paramref name="suggestionsPerWord"/> isn't positive.</exception>
        public SpellCheck(string text, IEnumerable<string> fieldNames, int corrections = 1, int suggestionsPerWord = 5)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(fieldNames);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(corrections);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(suggestionsPerWord);
            _fieldNames = fieldNames.ToArray();
            if (_fieldNames.Length == 0)
            {
                throw new ArgumentException("Pick at least one field the text is searched in, so Solr can check that a correction finds something.", nameof(fieldNames));
            }

            if (_fieldNames.Any(string.IsNullOrEmpty))
            {
                throw new ArgumentException("A field name is empty.", nameof(fieldNames));
            }

            _text = text;
            _corrections = corrections;
            _suggestionsPerWord = suggestionsPerWord;
        }

        internal override IEnumerable<Query> GetParameters(Builder dto)
        {
            if (string.IsNullOrWhiteSpace(_text))
            {
                yield break;
            }

            var fieldNames = _fieldNames.Select(fieldName => GetFieldName(fieldName, dto.Translations));
            yield return new Parameter("spellcheck", "true");
            // Solr checks a correction by searching for its text, so escaping keeps a user's minus or field:value from changing what that search finds.
            yield return new Parameter("spellcheck.q", QueryValue.EscapeWords(_text));
            yield return new Parameter("spellcheck.count", _suggestionsPerWord.ToString(CultureInfo.InvariantCulture));
            yield return new Parameter("spellcheck.collate", "true");
            yield return new Parameter("spellcheck.collateExtendedResults", "true");
            yield return new Parameter("spellcheck.maxCollations", _corrections.ToString(CultureInfo.InvariantCulture));

            // Without tries, Solr returns corrections without checking that they find anything.
            yield return new Parameter("spellcheck.maxCollationTries", Math.Max(LeastCorrectionTries, _corrections).ToString(CultureInfo.InvariantCulture));

            // Solr checks a correction by running it in place of the main query, so it has to be told which fields the plain text is searched in.
            yield return new Parameter("spellcheck.collateParam.defType", "edismax");
            yield return new Parameter("spellcheck.collateParam.qf", string.Join(" ", fieldNames));

            // On SolrCloud, each shard corrects the text with its own words, so a shard missing one of them offers the text half corrected,
            // and it can still find something through the other words. Requiring every word keeps only full corrections.
            yield return new Parameter("spellcheck.collateParam.mm", "100%");
        }
    }
}
