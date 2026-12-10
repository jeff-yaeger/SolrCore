namespace SolrCore.Serializer
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Models;

    /// <summary>Writes an atomic update such as <see cref="Models.Set"/> as its own type, even when the property is declared as <see cref="Models.IUpdate"/>. Reading one gives null.</summary>
    public sealed class SolrUpdateConverter : JsonConverter<IUpdate>
    {
        /// <inheritdoc />
        public override IUpdate? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            reader.Skip();
            return null;
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, IUpdate value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value, options.GetTypeInfo(value.GetType()));
        }
    }
}
