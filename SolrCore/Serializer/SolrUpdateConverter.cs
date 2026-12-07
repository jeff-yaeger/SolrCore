namespace SolrCore.Serializer
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Models;

    public sealed class SolrUpdateConverter : JsonConverter<IUpdate>
    {
        public override IUpdate? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            reader.Skip();
            return null;
        }

        public override void Write(Utf8JsonWriter writer, IUpdate value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value, value.GetType(), options);
        }
    }
}
