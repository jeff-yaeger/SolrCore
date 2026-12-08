namespace SolrCore.Models
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using Facets;
    using Grouping;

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

        [SolrFieldName("grouped")]
        public Dictionary<string, GroupedField<T>> Grouped { get; set; } = new Dictionary<string, GroupedField<T>>();

        public GroupedField<T> GetGroups(string fieldName)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            if (Grouped.TryGetValue(fieldName, out var groups) || Grouped.TryGetValue(GetSolrFieldName(fieldName), out groups))
            {
                return groups;
            }

            return new GroupedField<T>();
        }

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