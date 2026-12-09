namespace SolrCore.Serializer
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>Writes dates in UTC in the format Solr reads. See <see cref="Extensions.ToSolrValue(System.DateTime)"/>.</summary>
    public sealed class SolrDateTimeConverter : JsonConverter<DateTime>
    {
        /// <inheritdoc />
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return reader.GetDateTime();
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToSolrValue());
        }
    }
}
