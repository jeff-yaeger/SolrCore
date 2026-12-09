namespace SolrCore.QueryBuilder
{
    using System;
    using System.IO;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using Facets;

    /// <summary>The facets to work out, Solr's <c>json.facet</c> parameter.</summary>
    public class JsonFacet : Query
    {
        private readonly Facet[] _facets;

        /// <summary>Creates the parameter.</summary>
        /// <param name="facets">The facets.</param>
        /// <exception cref="ArgumentException">Two facets have the same name.</exception>
        public JsonFacet(params Facet[] facets)
        {
            ArgumentNullException.ThrowIfNull(facets);
            Facet.ThrowIfNamesRepeat(facets, nameof(facets));

            _facets = facets;
        }

        /// <inheritdoc />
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
