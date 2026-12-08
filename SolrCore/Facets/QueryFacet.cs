namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;
    using SolrCore.Query;

    public sealed class QueryFacet : Facet
    {
        private readonly IQuery _query;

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
