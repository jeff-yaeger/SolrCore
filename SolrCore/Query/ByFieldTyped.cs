namespace SolrCore.Query
{
    using System;
    using Models;
    using QueryBuilder;

    public class ByField<T> : Query, IQuote where T : SolrEntity<T>
    {
        private readonly string _name;
        private readonly object _value;
        private bool _quotes;

        public ByField(string name, object value)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _name = GetFieldName(name, SolrEntity<T>.Translations);
            _value = value ?? throw new ArgumentNullException(nameof(value), $"The value for {name} is null. To find documents where {name} is missing, use new Raw(\"-field_name:*\") with the Solr field name.");
        }

        public void AddQuotes()
        {
            _quotes = true;
        }

        public override string Render(Builder dto)
        {
            return RenderValue(dto, _quotes);
        }

        public string RenderQuoted(Builder dto)
        {
            return RenderValue(dto, true);
        }

        private string RenderValue(Builder dto, bool quoted)
        {
            var value = quoted ? QueryValue.Quote(_value) : QueryValue.Escape(_value);
            return $"{_name}:{value}";
        }
    }
}
