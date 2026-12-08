namespace SolrCore.QueryBuilder
{
    using System;
    using System.IO;
    using System.Linq;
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
            var repeatedName = facets.GroupBy(facet => facet.Name).FirstOrDefault(group => group.Count() > 1)?.Key;
            if (repeatedName != null)
            {
                throw new ArgumentException($"Two facets are named {repeatedName}. Give each facet its own name, because Solr returns the results by name.", nameof(facets));
            }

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
