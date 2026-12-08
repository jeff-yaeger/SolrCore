namespace SolrCore.QueryBuilder
{
    internal sealed class Parameter : Query
    {
        private readonly string _name;
        private readonly string _value;

        public Parameter(string name, string value)
        {
            _name = name;
            _value = value;
        }

        public override string Render(Builder dto)
        {
            return $"{_name}={_value}";
        }
    }
}
