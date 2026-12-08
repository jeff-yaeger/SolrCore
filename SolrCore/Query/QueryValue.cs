namespace SolrCore.Query
{
    using System;
    using System.Globalization;
    using System.Text;

    public static class QueryValue
    {
        private const string OpenRangeBound = "*";
        private const string SpecialCharacters = "+-&|!(){}[]^\"~*?:\\/";

        public static string Format(object? value)
        {
            return value switch
            {
                null => string.Empty,
                string text => text,
                bool flag => flag.ToSolrValue(),
                DateTime date => date.ToSolrValue(),
                DateTimeOffset date => date.UtcDateTime.ToSolrValue(),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString() ?? string.Empty
            };
        }

        public static string Escape(object? value)
        {
            var text = Format(value);
            if (text.Length == 0)
            {
                return "\"\"";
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

        public static string Quote(object? value)
        {
            var text = Format(value).Replace("\\", "\\\\").Replace("\"", "\\\"");
            return $"\"{text}\"";
        }

        public static string RangeBound(object? value)
        {
            var text = Format(value);
            return text.Length == 0 || text == OpenRangeBound ? OpenRangeBound : Quote(text);
        }
    }
}
