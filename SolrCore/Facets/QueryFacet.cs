namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;
    using SolrCore.Query;

    /// <summary>Counts the documents that match a query, and works out its sub-facets over them.</summary>
    public sealed class QueryFacet : Facet
    {
        private readonly IQuery _query;

        /// <summary>Creates the facet.</summary>
        /// <param name="name">The name the results come back under.</param>
        /// <param name="query">The documents to count.</param>
        public QueryFacet(string name, IQuery query)
            : base(name)
        {
            ArgumentNullException.ThrowIfNull(query);
            _query = query;
        }

        internal override void Write(Utf8JsonWriter writer, Builder builder)
        {
            var queryBuilder = new Builder(builder.Translations);
            _query.Build(queryBuilder);

            writer.WriteStartObject(Name);
            writer.WriteString("type", "query");
            writer.WriteString("q", queryBuilder.Sb.ToString());
            WriteOptions(writer, builder);
            writer.WriteEndObject();
        }
    }
}
