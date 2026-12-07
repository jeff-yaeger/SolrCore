namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;
    using System.Text;
    using Models;

    public class Builder
    {
        public readonly IList<DefaultQuery>? DefaultQueries;
        public readonly bool IgnoreDefaultQueries;
        public readonly StringBuilder Sb = new StringBuilder();
        public readonly IDictionary<string, string>? Translations;

        public Builder(IDictionary<string, string>? translations = null, IList<DefaultQuery>? defaultQueries = null, bool ignoreDefaultQueries = false)
        {
            IgnoreDefaultQueries = ignoreDefaultQueries;
            Translations = translations;
            DefaultQueries = defaultQueries;
        }
    }
}
