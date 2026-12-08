namespace SolrCore.Linq
{
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    internal sealed class FieldRangeQuery : Query
    {
        private readonly object? _end;
        private readonly bool _endIsIncluded;
        private readonly string _fieldName;
        private readonly object? _start;
        private readonly bool _startIsIncluded;

        private FieldRangeQuery(string fieldName, object? start, bool startIsIncluded, object? end, bool endIsIncluded)
        {
            _fieldName = fieldName;
            _start = start;
            _startIsIncluded = startIsIncluded || start == null;
            _end = end;
            _endIsIncluded = endIsIncluded || end == null;
        }

        public override string Render(Builder builder)
        {
            var opening = _startIsIncluded ? '[' : '{';
            var closing = _endIsIncluded ? ']' : '}';
            return $"{_fieldName}:{opening}{QueryValue.RangeBound(_start)} TO {QueryValue.RangeBound(_end)}{closing}";
        }

        public static FieldRangeQuery Above(string fieldName, object value, bool valueIsIncluded)
        {
            return new FieldRangeQuery(fieldName, value, valueIsIncluded, null, true);
        }

        public static FieldRangeQuery Below(string fieldName, object value, bool valueIsIncluded)
        {
            return new FieldRangeQuery(fieldName, null, true, value, valueIsIncluded);
        }
    }
}
