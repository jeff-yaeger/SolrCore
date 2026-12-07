namespace SolrCore.Query
{
    using System;
    using QueryBuilder;

    public class Raw : Query
    {
        private readonly string _query;

        public Raw(string query)
        {
            ArgumentException.ThrowIfNullOrEmpty(query);
            _query = query;
        }

        public override string Render(Builder dto)
        {
            return _query;
        }
    }
}
