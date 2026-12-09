namespace SolrCore.Facets
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using QueryBuilder;

    /// <summary>A JSON facet, added to a search with <see cref="T:SolrCore.QueryBuilder.JsonFacet"/> or inside another facet's <see cref="SubFacets"/>.</summary>
    public abstract class Facet
    {
        private readonly string? _excludeTag;
        private readonly IReadOnlyList<Facet> _subFacets = Array.Empty<Facet>();

        private protected Facet(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            Name = name;
        }

        /// <summary>The name the results come back under. Facets side by side need different names.</summary>
        public string Name { get; }

        /// <summary>
        /// A filter tag to leave out when counting this facet, so the other choices stay visible after the user picks one. Tag the filter with <see cref="T:SolrCore.QueryBuilder.TaggedFQ"/>.
        /// </summary>
        /// <exception cref="ArgumentException">The tag has characters Solr can't use in a tag.</exception>
        public string? ExcludeTag
        {
            get
            {
                return _excludeTag;
            }

            init
            {
                FilterTag.ThrowIfInvalid(value, nameof(ExcludeTag));
                _excludeTag = value;
            }
        }

        /// <summary>Facets worked out inside each bucket of this one.</summary>
        /// <exception cref="ArgumentException">Two of them have the same name.</exception>
        public IReadOnlyList<Facet> SubFacets
        {
            get
            {
                return _subFacets;
            }

            init
            {
                ArgumentNullException.ThrowIfNull(value);
                ThrowIfNamesRepeat(value, nameof(SubFacets));
                _subFacets = value.ToArray();
            }
        }

        internal static void ThrowIfNamesRepeat(IEnumerable<Facet> facets, string parameterName)
        {
            var repeatedName = facets.GroupBy(facet => facet.Name).FirstOrDefault(group => group.Count() > 1)?.Key;
            if (repeatedName != null)
            {
                throw new ArgumentException($"Two facets are named {repeatedName}. Give each facet its own name, because Solr returns the results by name. Facets on the same field need names of your own, so use new {nameof(TermsFacet)}, {nameof(RangeFacet)} or {nameof(QueryFacet)}.", parameterName);
            }
        }

        internal abstract void Write(Utf8JsonWriter writer, Builder builder);

        private protected void WriteOptions(Utf8JsonWriter writer, Builder builder)
        {
            if (_excludeTag != null)
            {
                writer.WriteStartObject("domain");
                writer.WriteString("excludeTags", _excludeTag);
                writer.WriteEndObject();
            }

            if (_subFacets.Count > 0)
            {
                writer.WriteStartObject("facet");
                foreach (var subFacet in _subFacets)
                {
                    subFacet.Write(writer, builder);
                }

                writer.WriteEndObject();
            }
        }

        private protected static string GetFieldName(string fieldName, Builder builder)
        {
            if (builder.Translations != null && builder.Translations.TryGetValue(fieldName, out var solrFieldName))
            {
                return solrFieldName;
            }

            return fieldName;
        }
    }
}
