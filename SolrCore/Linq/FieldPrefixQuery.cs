namespace SolrCore.Linq
{
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    internal sealed class FieldPrefixQuery : Query
    {
        private readonly string _fieldName;
        private readonly string _prefix;

        public FieldPrefixQuery(string fieldName, string prefix)
        {
            _fieldName = fieldName;
            _prefix = prefix;
        }

        public override string Render(Builder builder)
        {
            return $"{_fieldName}:{QueryValue.Escape(_prefix)}*";
        }
    }
}
