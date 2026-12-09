namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;

    /// <summary>Counts the documents for each value of a field, most common first. On SolrCloud the counts are refined, so they're exact.</summary>
    public sealed class TermsFacet : Facet
    {
        /// <summary>A limit that returns every value.</summary>
        public const int AllValues = -1;

        private readonly string _fieldName;
        private readonly int _limit;

        /// <summary>Creates the facet.</summary>
        /// <param name="name">The name the results come back under.</param>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <param name="limit">How many values to return, or <see cref="AllValues"/>.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is below <see cref="AllValues"/>.</exception>
        public TermsFacet(string name, string fieldName, int limit = 10)
            : base(name)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, AllValues);
            _fieldName = fieldName;
            _limit = limit;
        }

        internal override void Write(Utf8JsonWriter writer, Builder builder)
        {
            writer.WriteStartObject(Name);
            writer.WriteString("type", "terms");
            writer.WriteString("field", GetFieldName(_fieldName, builder));
            writer.WriteNumber("limit", _limit);

            // On SolrCloud each shard only reports its own top values, so without refine the counts can come back too low.
            writer.WriteBoolean("refine", true);
            WriteOptions(writer, builder);
            writer.WriteEndObject();
        }
    }
}
