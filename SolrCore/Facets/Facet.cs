namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;

    public abstract class Facet
    {
        private protected Facet(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            Name = name;
        }

        private readonly string? _excludeTag;

        public string Name { get; }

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

        internal abstract void Write(Utf8JsonWriter writer, Builder builder);

        private protected void WriteDomain(Utf8JsonWriter writer)
        {
            if (_excludeTag == null)
            {
                return;
            }

            writer.WriteStartObject("domain");
            writer.WriteString("excludeTags", _excludeTag);
            writer.WriteEndObject();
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
