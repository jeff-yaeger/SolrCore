namespace SolrCore.Query
{
    using System;
    using QueryBuilder;

    /// <summary>Solr query text sent as it is, with nothing escaped. Use it for syntax SolrCore has no type for, and never with text from users.</summary>
    public class Raw : Query
    {
        private readonly string _query;

        /// <summary>Creates the clause.</summary>
        /// <param name="query">The Solr query text.</param>
        /// <exception cref="ArgumentException"><paramref name="query"/> is empty.</exception>
        public Raw(string query)
        {
            ArgumentException.ThrowIfNullOrEmpty(query);
            _query = query;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return _query;
        }
    }
}
