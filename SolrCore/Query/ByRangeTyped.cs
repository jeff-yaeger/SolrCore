namespace SolrCore.Query
{
    using System;
    using Models;
    using QueryBuilder;

    public class ByRange<T> : Query where T : SolrEntity<T>
    {
        private readonly object? _end;
        private readonly string _name;
        private readonly object? _start;

        public ByRange(string name, object? start, object? end)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _name = GetFieldName(name, SolrEntity<T>.Translations);
            _start = start;
            _end = end;
        }

        public override string Render(Builder dto)
        {
            return $"{_name}:[{QueryValue.RangeBound(_start)} TO {QueryValue.RangeBound(_end)}]";
        }
    }
}
