namespace SolrCore.Query
{
    using System;
    using QueryBuilder;

    public class ByField : Query, IQuote
    {
        private readonly string _name;
        private readonly object? _value;
        private bool _quotes;

        public ByField(string name, object? value)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _name = name;
            _value = value;
        }

        public void AddQuotes()
        {
            _quotes = true;
        }

        public override string Render(Builder dto)
        {
            var value = _quotes ? QueryValue.Quote(_value) : QueryValue.Escape(_value);
            return $"{GetFieldName(_name, dto.Translations)}:{value}";
        }
    }
}
