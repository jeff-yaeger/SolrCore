namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;
    using System.Text;
    using Models;

    /// <summary>Holds the text of a search while it's built, with the field names, default queries and default rows to use.</summary>
    public class Builder
    {
        /// <summary>The default queries to add, such as the soft delete check.</summary>
        public readonly IList<DefaultQuery>? DefaultQueries;
        /// <summary>The rows to ask for when the search doesn't say.</summary>
        public readonly int? DefaultRows;
        /// <summary>True to leave the default queries out.</summary>
        public readonly bool IgnoreDefaultQueries;
        /// <summary>The text built so far.</summary>
        public readonly StringBuilder Sb = new StringBuilder();
        /// <summary>Solr field names by property name.</summary>
        public readonly IDictionary<string, string>? Translations;

        /// <summary>Creates a builder.</summary>
        /// <param name="translations">Solr field names by property name.</param>
        /// <param name="defaultQueries">The default queries to add, such as the soft delete check.</param>
        /// <param name="ignoreDefaultQueries">True to leave the default queries out.</param>
        /// <param name="defaultRows">The rows to ask for when the search doesn't say.</param>
        public Builder(IDictionary<string, string>? translations = null, IList<DefaultQuery>? defaultQueries = null, bool ignoreDefaultQueries = false, int? defaultRows = null)
        {
            IgnoreDefaultQueries = ignoreDefaultQueries;
            Translations = translations;
            DefaultQueries = defaultQueries;
            DefaultRows = defaultRows;
        }
    }
}
