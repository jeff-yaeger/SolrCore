namespace SolrCore.Serializer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Facets;

    internal sealed class FacetResultsConverter : JsonConverter<FacetResults>
    {
        private const string BucketsProperty = "buckets";
        private const string CountProperty = "count";
        private const string ValueProperty = "val";

        public override FacetResults Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var count = 0L;
            var buckets = new Dictionary<string, IReadOnlyList<FacetBucket>>();
            var counts = new Dictionary<string, long>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.NameEquals(CountProperty))
                {
                    count = property.Value.GetInt64();
                }
                else if (property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty(BucketsProperty, out var bucketArray))
                {
                    buckets[property.Name] = bucketArray.EnumerateArray().Select(ReadBucket).ToArray();
                }
                else if (property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty(CountProperty, out var queryCount))
                {
                    counts[property.Name] = queryCount.GetInt64();
                }
            }

            return new FacetResults(count, buckets, counts);
        }

        public override void Write(Utf8JsonWriter writer, FacetResults value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber(CountProperty, value.Count);
            foreach (var (name, buckets) in value.Buckets)
            {
                writer.WriteStartObject(name);
                writer.WriteStartArray(BucketsProperty);
                foreach (var bucket in buckets)
                {
                    writer.WriteStartObject();
                    writer.WriteString(ValueProperty, bucket.Value);
                    writer.WriteNumber(CountProperty, bucket.Count);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            foreach (var (name, count) in value.Counts)
            {
                writer.WriteStartObject(name);
                writer.WriteNumber(CountProperty, count);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        private static FacetBucket ReadBucket(JsonElement bucket)
        {
            var value = bucket.GetProperty(ValueProperty);
            var text = value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
            return new FacetBucket(text, bucket.GetProperty(CountProperty).GetInt64());
        }
    }
}
