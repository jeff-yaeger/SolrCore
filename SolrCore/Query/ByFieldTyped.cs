namespace SolrCore.Query
{
    using System;
    using Models;
    using QueryBuilder;

    public class ByField<T> : Query, IQuote where T : SolrEntity<T>
    {
        private readonly string _name;
        private readonly object? _value;
        private bool _quotes;

        public ByField(string name, object? value)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _name = GetFieldName(name, SolrEntity<T>.Translations);
            _value = value;
        }

        public void AddQuotes()
        {
            _quotes = true;
        }

        public override string Render(Builder dto)
        {
            var value = _quotes ? QueryValue.Quote(_value) : QueryValue.Escape(_value);
            return $"{_name}:{value}";
        }
    }
}
