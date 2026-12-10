namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>
    /// Finds values of a field that complete what the user typed, for a search box's dropdown, like "Bike Helmet" for "bik". Read them from <c>Completions</c> on the response.
    /// Only values of the search's matches come back, so filters and soft deletes apply, and it needs no change to Solr's config.
    /// Add one to a search: a second one would use the same names in the request and the response.
    /// </summary>
    public class Autocomplete : MultiParameterQuery
    {
        internal const string StartKey = "solrcore_completions_start";
        internal const string WordKey = "solrcore_completions_words";
        private const string StartPatternParameter = "solrcore.completions.start";
        private const string WordPatternParameter = "solrcore.completions.words";

        // Java regular expressions: i and u ignore case in any language, s lets a value span lines.
        private const string IgnoreCase = "(?isu)";

        // A later word starts after any character that isn't a letter or digit, like a space, a hyphen or a bracket.
        private const string AfterWordBreak = @".*[^\p{L}\p{N}]";

        private readonly bool _anyWord;
        private readonly int _count;
        private readonly string _fieldName;
        private readonly string _text;

        /// <summary>Creates the autocomplete.</summary>
        /// <param name="fieldName">
        /// The property name, or the Solr field name. Use a string field, or a list of strings. With Solr's stock schema, a text field returns nothing,
        /// because Solr can't count its words, and number and date fields throw a <see cref="SolrException"/>.
        /// </param>
        /// <param name="text">What the user typed so far. Spaces before it are ignored. Empty text finds nothing.</param>
        /// <param name="count">The most values to return that start with the text, and the most where a later word does.</param>
        /// <param name="anyWord">False finds only values that start with the text.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> isn't positive.</exception>
        public Autocomplete(string fieldName, string text, int count = 10, bool anyWord = true)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentNullException.ThrowIfNull(text);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
            _fieldName = fieldName;
            _text = text.TrimStart();
            _count = count;
            _anyWord = anyWord;
        }

        internal override IEnumerable<Query> GetParameters(Builder dto)
        {
            if (string.IsNullOrWhiteSpace(_text))
            {
                yield break;
            }

            // The patterns go in parameters of their own, so nothing in what the user typed has to be escaped for Solr's local parameters.
            var fieldName = GetFieldName(_fieldName, dto.Translations);
            var quotedText = Quote(_text);
            yield return new Parameter("facet", "true");

            // On SolrCloud, Solr ignores the limit, minimum count and sort in local parameters when it adds up the shards' counts, so they're set for the field.
            yield return new Parameter($"f.{fieldName}.facet.limit", _count.ToString(CultureInfo.InvariantCulture));
            yield return new Parameter($"f.{fieldName}.facet.mincount", "1");
            yield return new Parameter($"f.{fieldName}.facet.sort", "count");
            yield return new Parameter("facet.field", CreateFacet(StartKey, StartPatternParameter, fieldName));
            yield return new Parameter(StartPatternParameter, $"{IgnoreCase}{quotedText}.*");
            if (_anyWord)
            {
                yield return new Parameter("facet.field", CreateFacet(WordKey, WordPatternParameter, fieldName));
                yield return new Parameter(WordPatternParameter, $"{IgnoreCase}{AfterWordBreak}{quotedText}.*");
            }
        }

        // \Q and \E make Java read the text as plain characters. A \E in the text would end that early, so it's written outside the quotes.
        private static string Quote(string text)
        {
            return $@"\Q{text.Replace(@"\E", @"\E\\E\Q", StringComparison.Ordinal)}\E";
        }

        private static string CreateFacet(string key, string patternParameter, string fieldName)
        {
            return $"{{!key={key} facet.matches=${patternParameter}}}{fieldName}";
        }
    }
}
