namespace SolrCore.Serializer
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Facets;

    /// <summary>Reads the facet results Solr returns into <see cref="FacetResults"/> and writes them back. It's public so a JsonSerializerContext in the app, made for Native AOT, can use it.</summary>
    public sealed class FacetResultsConverter : JsonConverter<FacetResults>
    {
        private const string BucketsProperty = "buckets";
        private const string CountProperty = "count";
        private const string ValueProperty = "val";

        /// <inheritdoc />
        public override FacetResults Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            return ReadResults(document.RootElement, isBucket: false);
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, FacetResults value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber(CountProperty, value.Count);
            WriteFacets(writer, value);
            writer.WriteEndObject();
        }

        private static FacetResults ReadResults(JsonElement results, bool isBucket)
        {
            var count = 0L;
            var buckets = new Dictionary<string, IReadOnlyList<FacetBucket>>();
            var queryFacets = new Dictionary<string, FacetResults>();
            var stats = new Dictionary<string, string>();
            foreach (var property in results.EnumerateObject())
            {
                if (property.NameEquals(CountProperty))
                {
                    count = property.Value.GetInt64();
                }
                else if (isBucket && property.NameEquals(ValueProperty))
                {
                    continue;
                }
                else if (property.Value.ValueKind == JsonValueKind.Number)
                {
                    stats[property.Name] = property.Value.GetRawText();
                }
                else if (property.Value.ValueKind == JsonValueKind.String)
                {
                    stats[property.Name] = property.Value.GetString() ?? string.Empty;
                }
                else if (property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty(BucketsProperty, out var bucketArray))
                {
                    buckets[property.Name] = bucketArray.EnumerateArray().Select(ReadBucket).ToArray();
                }
                else if (property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty(CountProperty, out _))
                {
                    queryFacets[property.Name] = ReadResults(property.Value, isBucket: false);
                }
            }

            return new FacetResults(count, buckets, queryFacets, stats);
        }

        // A bucket holds its value and count, plus the results of any facets nested inside it.
        private static FacetBucket ReadBucket(JsonElement bucket)
        {
            var value = bucket.GetProperty(ValueProperty);
            var text = value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
            var hasNestedFacets = bucket.EnumerateObject().Any(property => !property.NameEquals(ValueProperty) && !property.NameEquals(CountProperty));
            return new FacetBucket(text, bucket.GetProperty(CountProperty).GetInt64())
            {
                Facets = hasNestedFacets ? ReadResults(bucket, isBucket: true) : FacetResults.Empty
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

            foreach (var (name, text) in results.Stats)
            {
                writer.WritePropertyName(name);
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    writer.WriteRawValue(text);
                }
                else
                {
                    writer.WriteStringValue(text);
                }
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
