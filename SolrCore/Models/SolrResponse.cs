namespace SolrCore.Models
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Reflection;
    using Autocompletion;
    using Facets;
    using Grouping;
    using SpellChecking;

    /// <summary>What Solr returned for a search.</summary>
    /// <typeparam name="T">The class each document is read into.</typeparam>
    public class SolrResponse<T>
    {
        /// <summary>The header of the response.</summary>
        [SolrFieldName("responseHeader")]
        public ResponseHeader ResponseHeader { get; set; } = new ResponseHeader();

        /// <summary>The documents found, and how many match in all.</summary>
        [SolrFieldName("response")]
        public DocResponse<T> Response { get; set; } = new DocResponse<T>();

        /// <summary>The cursor mark for the next page, when the search used one. It's the same as the one sent once there are no more pages.</summary>
        [SolrFieldName("nextCursorMark")]
        public string? NextCursorMark { get; set; }

        /// <summary>The facet results, when the search asked for facets.</summary>
        [SolrFieldName("facets")]
        public FacetResults Facets { get; set; } = new FacetResults();

        /// <summary>Highlighted snippets by document id, then by Solr field name. <see cref="GetSnippets(string, string)"/> is easier to use.</summary>
        [SolrFieldName("highlighting")]
        public Dictionary<string, Dictionary<string, List<string>>> Highlighting { get; set; } = new Dictionary<string, Dictionary<string, List<string>>>();

        /// <summary>Groups by Solr field name, when the search grouped its results. <see cref="GetGroups(string)"/> is easier to use.</summary>
        [SolrFieldName("grouped")]
        public Dictionary<string, GroupedField<T>> Grouped { get; set; } = new Dictionary<string, GroupedField<T>>();

        /// <summary>
        /// What Solr's spell check found, when the search asked for a <see cref="QueryBuilder.SpellCheck"/>. Empty when nothing is misspelled,
        /// or when the core's /select handler doesn't run the spellcheck component.
        /// </summary>
        [SolrFieldName("spellcheck")]
        public SpellCheckResults SpellCheck { get; set; } = new SpellCheckResults();

        /// <summary>
        /// The documents collapsed into each kept one, by the collapsed field's value, when the search asked for them with a <see cref="QueryBuilder.Collapse"/>.
        /// <see cref="GetCollapsed(string)"/> is easier to use.
        /// </summary>
        [SolrFieldName("expanded")]
        public Dictionary<string, DocResponse<T>> Collapsed { get; set; } = new Dictionary<string, DocResponse<T>>();

        /// <summary>The values that complete what the user typed, when the search asked for them with an <see cref="QueryBuilder.Autocomplete"/>.</summary>
        [SolrFieldName("facet_counts")]
        public CompletionResults Completions { get; set; } = new CompletionResults();

        /// <summary>Finds the documents collapsed into the kept document with a value. Only kept documents that had others collapsed into them have any.</summary>
        /// <param name="value">
        /// The kept document's value, as Solr writes it: the text of a string, the digits of an int, like <c>product.Size.ToString(CultureInfo.InvariantCulture)</c>,
        /// or a float with at least one decimal place, like "2.0" or "2.5". Null finds the documents without a value, when <see cref="QueryBuilder.CollapseMissing.KeepOne"/> kept one of them.
        /// </param>
        /// <returns>The collapsed documents and how many there are in all, or an empty result when nothing was collapsed into that value.</returns>
        public DocResponse<T> GetCollapsed(string? value)
        {
            // Solr lists the documents without a value under an empty name.
            return Collapsed.TryGetValue(value ?? string.Empty, out var collapsed) ? collapsed : new DocResponse<T>();
        }

        /// <summary>Finds the groups for a field.</summary>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <returns>The groups, or an empty result when the search didn't group on the field.</returns>
        public GroupedField<T> GetGroups(string fieldName)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            if (Grouped.TryGetValue(fieldName, out var groups) || Grouped.TryGetValue(GetSolrFieldName(fieldName), out groups))
            {
                return groups;
            }

            return new GroupedField<T>();
        }

        /// <summary>Finds the highlighted snippets of one field in one document.</summary>
        /// <param name="id">The document's id.</param>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <returns>The snippets, or an empty list when the field had nothing to highlight.</returns>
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

        [UnconditionalSuppressMessage("Trimming", "IL2090", Justification = "If trimming removed the property, GetProperty returns null and the name is used as given, which works when it's the Solr field name. A JSON context keeps the properties of the documents it reads, because the code it generates looks them up by name.")]
        private static string GetSolrFieldName(string propertyName)
        {
            return typeof(T).GetProperty(propertyName)?.GetCustomAttribute<SolrFieldNameAttribute>(inherit: true)?.Name ?? propertyName;
        }
    }
}