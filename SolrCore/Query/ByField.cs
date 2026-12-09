namespace SolrCore.Query
{
    using System;
    using QueryBuilder;

    /// <summary>Matches documents where a field has a value: <c>name_s:red</c>. The value is escaped, so it can hold any text.</summary>
    public class ByField : Query, IQuote
    {
        private readonly string _name;
        private readonly object _value;
        private bool _quotes;

        /// <summary>Creates the clause.</summary>
        /// <param name="name">The property name, or the Solr field name.</param>
        /// <param name="value">
        /// The value. Dates are written in Solr's format, and numbers in the invariant culture.
        /// An enum is written by its name, like <c>Large</c>, which matches a property saved with JsonStringEnumConverter.
        /// SolrCore saves other enums as numbers, so pass the number for those: <c>(int)Size.Large</c>.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="value"/> is null. To find documents without the field, use <see cref="Raw"/> with <c>-field_name:*</c>.</exception>
        public ByField(string name, object value)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _name = name;
            _value = value ?? throw new ArgumentNullException(nameof(value), $"The value for {name} is null. To find documents where {name} is missing, use new Raw(\"-field_name:*\") with the Solr field name.");
        }

        /// <inheritdoc />
        public void AddQuotes()
        {
            _quotes = true;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return RenderValue(dto, _quotes);
        }

        /// <inheritdoc />
        public string RenderQuoted(Builder dto)
        {
            return RenderValue(dto, true);
        }

        private string RenderValue(Builder dto, bool quoted)
        {
            var value = quoted ? QueryValue.Quote(_value) : QueryValue.Escape(_value);
            return $"{GetFieldName(_name, dto.Translations)}:{value}";
        }
    }
}
