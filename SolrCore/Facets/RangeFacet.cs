namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;

    public sealed class RangeFacet : Facet
    {
        private readonly string _fieldName;
        private readonly Action<Utf8JsonWriter> _writeRange;

        public RangeFacet(string name, string fieldName, double start, double end, double gap)
            : base(name)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(end, start);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(gap);
            _fieldName = fieldName;
            _writeRange = writer =>
            {
                writer.WriteNumber("start", start);
                writer.WriteNumber("end", end);
                writer.WriteNumber("gap", gap);
            };
        }

        public RangeFacet(string name, string fieldName, DateTime start, DateTime end, string gap)
            : base(name)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(end, start);
            ArgumentException.ThrowIfNullOrEmpty(gap);
            _fieldName = fieldName;
            _writeRange = writer =>
            {
                writer.WriteString("start", start.ToSolrValue());
                writer.WriteString("end", end.ToSolrValue());
                writer.WriteString("gap", gap);
            };
        }

        internal override void Write(Utf8JsonWriter writer, Builder builder)
        {
            writer.WriteStartObject(Name);
            writer.WriteString("type", "range");
            writer.WriteString("field", GetFieldName(_fieldName, builder));
            _writeRange(writer);
            WriteOptions(writer, builder);
            writer.WriteEndObject();
        }
    }
}
