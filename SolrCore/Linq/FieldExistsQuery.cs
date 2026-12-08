namespace SolrCore.Linq
{
    using SolrCore.QueryBuilder;

    internal sealed class FieldExistsQuery : Query
    {
        private readonly string _fieldName;

        public FieldExistsQuery(string fieldName)
        {
            _fieldName = fieldName;
        }

        public override string Render(Builder builder)
        {
            return $"{_fieldName}:*";
        }
    }
}
