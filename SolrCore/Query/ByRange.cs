namespace SolrCore.Query
{
    using System;
    using QueryBuilder;

    public class ByRange : Query
    {
        private readonly object? _end;
        private readonly string _name;
        private readonly object? _start;

        public ByRange(string name, object? start, object? end)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _name = name;
            _start = start;
            _end = end;
        }

        public override string Render(Builder dto)
        {
            return $"{GetFieldName(_name, dto.Translations)}:[{QueryValue.RangeBound(_start)} TO {QueryValue.RangeBound(_end)}]";
        }
    }
}
