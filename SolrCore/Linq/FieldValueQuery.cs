namespace SolrCore.Linq
{
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    internal sealed class FieldValueQuery : Query
    {
        private readonly string _fieldName;
        private readonly object _value;

        public FieldValueQuery(string fieldName, object value)
        {
            _fieldName = fieldName;
            _value = value;
        }

        public override string Render(Builder builder)
        {
            return $"{_fieldName}:{QueryValue.Escape(_value)}";
        }
    }
}
