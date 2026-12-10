namespace SolrCore.Serializer
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Reads a value as text. Solr sends a value as text, a number or true/false depending on the field, and callers want one readable form.
    /// It's public so a JsonSerializerContext in the app, made for Native AOT, can use it.
    /// </summary>
    public sealed class SolrValueTextConverter : JsonConverter<string>
    {
        /// <inheritdoc />
        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                return reader.GetString() ?? string.Empty;
            }

            using var document = JsonDocument.ParseValue(ref reader);
            return document.RootElement.GetRawText();
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value);
        }
    }
}
