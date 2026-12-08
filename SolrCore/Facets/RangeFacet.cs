namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;

    /// <summary>Counts documents in ranges of a numeric or date field.</summary>
    public sealed class RangeFacet : Facet
    {
        private readonly string _fieldName;
        private readonly Action<Utf8JsonWriter> _writeRange;

        /// <summary>Creates a facet over number ranges.</summary>
        /// <param name="name">The name the results come back under.</param>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <param name="start">The start of the first range.</param>
        /// <param name="end">The end of the last range.</param>
        /// <param name="gap">The size of each range.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="end"/> isn't after <paramref name="start"/>, or <paramref name="gap"/> isn't positive.</exception>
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

        /// <summary>Creates a facet over date ranges.</summary>
        /// <param name="name">The name the results come back under.</param>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <param name="start">The start of the first range.</param>
        /// <param name="end">The end of the last range.</param>
        /// <param name="gap">The size of each range in Solr date math, for example <c>+1MONTH</c> or <c>+7DAYS</c>.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="end"/> isn't after <paramref name="start"/>.</exception>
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
