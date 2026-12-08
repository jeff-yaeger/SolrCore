namespace SolrCore.Models
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using Facets;

    public class SolrResponse<T>
    {
        [SolrFieldName("responseHeader")]
        public ResponseHeader ResponseHeader { get; set; } = new ResponseHeader();

        [SolrFieldName("response")]
        public DocResponse<T> Response { get; set; } = new DocResponse<T>();

        [SolrFieldName("nextCursorMark")]
        public string? NextCursorMark { get; set; }

        [SolrFieldName("facets")]
        public FacetResults Facets { get; set; } = new FacetResults();

        [SolrFieldName("highlighting")]
        public Dictionary<string, Dictionary<string, List<string>>> Highlighting { get; set; } = new Dictionary<string, Dictionary<string, List<string>>>();

        public IReadOnlyList<string> GetSnippets(string id, string fieldName)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            if (!Highlighting.TryGetValue(id, out var fields))
            {
                return Array.Empty<string>();
            }

            if (fields.TryGetValue(fieldName, out var snippets) || fields.TryGetValue(GetSolrFieldName(fieldName), out snippets))
            {
                return snippets;
            }

            return Array.Empty<string>();
        }

        private static string GetSolrFieldName(string propertyName)
        {
            return typeof(T).GetProperty(propertyName)?.GetCustomAttribute<SolrFieldNameAttribute>(inherit: true)?.Name ?? propertyName;
        }
    }
}