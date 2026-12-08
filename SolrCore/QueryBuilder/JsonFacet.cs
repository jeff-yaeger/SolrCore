namespace SolrCore.QueryBuilder
{
    using System;
    using System.IO;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using Facets;

    public class JsonFacet : Query
    {
        private readonly Facet[] _facets;

        public JsonFacet(params Facet[] facets)
        {
            ArgumentNullException.ThrowIfNull(facets);
            Facet.ThrowIfNamesRepeat(facets, nameof(facets));

            _facets = facets;
        }

        public override string Render(Builder dto)
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                writer.WriteStartObject();
                foreach (var facet in _facets)
                {
                    facet.Write(writer, dto);
                }

                writer.WriteEndObject();
            }

            return $"json.facet={Encoding.UTF8.GetString(stream.ToArray())}";
        }
    }
}
