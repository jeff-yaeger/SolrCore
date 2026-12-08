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

        public string Name { get; }

        internal abstract void Write(Utf8JsonWriter writer, Builder builder);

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
