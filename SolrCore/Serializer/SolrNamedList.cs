namespace SolrCore.Serializer
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;

    internal static class SolrNamedList
    {
        // Solr writes these lists as [name, value, name, value]. A json.nl setting in the handler's defaults writes them as an object (map),
        // as [[name, value]] (arrarr), or as [{name: value}] (arrmap) instead.
        public static IEnumerable<KeyValuePair<string, JsonElement>> Read(JsonElement list)
        {
            if (list.ValueKind == JsonValueKind.Object)
            {
                return ReadObject(list);
            }

            if (list.ValueKind != JsonValueKind.Array)
            {
                return Enumerable.Empty<KeyValuePair<string, JsonElement>>();
            }

            var items = list.EnumerateArray().ToArray();
            if (items.Length == 0)
            {
                return Enumerable.Empty<KeyValuePair<string, JsonElement>>();
            }

            return items[0].ValueKind switch
            {
                JsonValueKind.Array => items.Where(pair => pair.GetArrayLength() == 2).Select(pair => CreateEntry(pair[0], pair[1])).ToArray(),
                JsonValueKind.Object => items.SelectMany(ReadObject).ToArray(),
                _ => Enumerable.Range(0, items.Length / 2).Select(index => CreateEntry(items[index * 2], items[(index * 2) + 1])).ToArray()
            };
        }

        private static KeyValuePair<string, JsonElement>[] ReadObject(JsonElement list)
        {
            return list.EnumerateObject().Select(property => new KeyValuePair<string, JsonElement>(property.Name, property.Value)).ToArray();
        }

        // Solr writes a missing name as null, like the count of documents without a value when facet.missing is on.
        private static KeyValuePair<string, JsonElement> CreateEntry(JsonElement name, JsonElement value)
        {
            return new KeyValuePair<string, JsonElement>(name.ValueKind == JsonValueKind.String ? name.GetString() ?? string.Empty : string.Empty, value);
        }
    }
}
