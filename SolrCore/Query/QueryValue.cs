namespace SolrCore.Query
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>Writes values for Solr query text.</summary>
    public static class QueryValue
    {
        private const string OpenRangeBound = "*";
        private const string SpecialCharacters = "+-&|!(){}[]^\"~*?:\\/";
        private static readonly Regex Word = new Regex(@"\S+", RegexOptions.Compiled);

        /// <summary>
        /// Writes a value as text: dates in Solr's UTC format, booleans in lower case and numbers in the invariant culture.
        /// A DateOnly is written as midnight UTC, and a TimeOnly the way System.Text.Json saves it.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The text, or an empty string for null.</returns>
        public static string Format(object? value)
        {
            return value switch
            {
                null => string.Empty,
                string text => text,
                bool flag => flag.ToSolrValue(),
                DateTime date => date.ToSolrValue(),
                DateTimeOffset date => date.UtcDateTime.ToSolrValue(),
                DateOnly date => date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).ToSolrValue(),
                // System.Text.Json saves a TimeOnly in the TimeSpan "c" format, so a search uses the same text.
                TimeOnly time => time.ToTimeSpan().ToString("c", CultureInfo.InvariantCulture),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString() ?? string.Empty
            };
        }

        /// <summary>
        /// Writes a value with a backslash before every character Solr treats as syntax, and before spaces.
        /// The words AND, OR and NOT on their own also get a backslash, so Solr reads them as values instead of operators.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The escaped text, or <c>""</c> for an empty value.</returns>
        public static string Escape(object? value)
        {
            var text = Format(value);
            if (text.Length == 0)
            {
                return "\"\"";
            }

            if (text is "AND" or "OR" or "NOT")
            {
                return "\\" + text;
            }

            var escaped = new StringBuilder(text.Length);
            foreach (var character in text)
            {
                if (SpecialCharacters.Contains(character) || char.IsWhiteSpace(character))
                {
                    escaped.Append('\\');
                }

                escaped.Append(character);
            }

            return escaped.ToString();
        }

        /// <summary>Writes a value in double quotes, so Solr reads it as one phrase.</summary>
        /// <param name="value">The value.</param>
        /// <returns>The quoted text.</returns>
        public static string Quote(object? value)
        {
            var text = Format(value).Replace("\\", "\\\\").Replace("\"", "\\\"");
            return $"\"{text}\"";
        }

        /// <summary>Writes one end of a range.</summary>
        /// <param name="value">The value, or null for an open end.</param>
        /// <returns>The quoted value, or <c>*</c> for an open end.</returns>
        public static string RangeBound(object? value)
        {
            var text = Format(value);
            return text.Length == 0 || text == OpenRangeBound ? OpenRangeBound : Quote(text);
        }

        // Escapes each word on its own and keeps the spaces, so Solr still sees separate words but reads none of them as query syntax.
        internal static string EscapeWords(string text)
        {
            return Word.Replace(text, word => Escape(word.Value));
        }

        internal static string Unescape(string text)
        {
            if (!text.Contains('\\'))
            {
                return text;
            }

            var unescaped = new StringBuilder(text.Length);
            for (var index = 0; index < text.Length; index++)
            {
                if (text[index] == '\\' && index + 1 < text.Length)
                {
                    index++;
                }

                unescaped.Append(text[index]);
            }

            return unescaped.ToString();
        }
    }
}
