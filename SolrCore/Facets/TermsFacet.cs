namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;

    public sealed class TermsFacet : Facet
    {
        public const int AllValues = -1;

        private readonly string _fieldName;
        private readonly int _limit;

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
