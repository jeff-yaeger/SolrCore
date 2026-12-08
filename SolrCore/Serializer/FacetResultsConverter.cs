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
            return ReadResults(document.RootElement);
        }

        public override void Write(Utf8JsonWriter writer, FacetResults value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber(CountProperty, value.Count);
            WriteFacets(writer, value);
            writer.WriteEndObject();
        }

        private static FacetResults ReadResults(JsonElement results)
        {
            var count = 0L;
            var buckets = new Dictionary<string, IReadOnlyList<FacetBucket>>();
            var queryFacets = new Dictionary<string, FacetResults>();
            foreach (var property in results.EnumerateObject())
            {
                if (property.NameEquals(CountProperty))
                {
                    count = property.Value.GetInt64();
                }
                else if (property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty(BucketsProperty, out var bucketArray))
                {
                    buckets[property.Name] = bucketArray.EnumerateArray().Select(ReadBucket).ToArray();
                }
                else if (property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty(CountProperty, out _))
                {
                    queryFacets[property.Name] = ReadResults(property.Value);
                }
            }

            return new FacetResults(count, buckets, queryFacets);
        }

        // A bucket holds its value and count, plus the results of any facets nested inside it.
        private static FacetBucket ReadBucket(JsonElement bucket)
        {
            var value = bucket.GetProperty(ValueProperty);
            var text = value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
            var hasNestedFacets = bucket.EnumerateObject().Any(property => property.Value.ValueKind == JsonValueKind.Object);
            return new FacetBucket(text, bucket.GetProperty(CountProperty).GetInt64())
            {
                Facets = hasNestedFacets ? ReadResults(bucket) : FacetResults.Empty
            };
        }

        private static void WriteFacets(Utf8JsonWriter writer, FacetResults results)
        {
            foreach (var (name, buckets) in results.Buckets)
            {
                writer.WriteStartObject(name);
                writer.WriteStartArray(BucketsProperty);
                foreach (var bucket in buckets)
                {
                    writer.WriteStartObject();
                    writer.WriteString(ValueProperty, bucket.Value);
                    writer.WriteNumber(CountProperty, bucket.Count);
                    WriteFacets(writer, bucket.Facets);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            foreach (var (name, queryFacet) in results.QueryFacets)
            {
                writer.WriteStartObject(name);
                writer.WriteNumber(CountProperty, queryFacet.Count);
                WriteFacets(writer, queryFacet);
                writer.WriteEndObject();
            }
        }
    }
}
