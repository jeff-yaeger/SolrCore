namespace SolrCore.QueryBuilder
{
    using System.Diagnostics.CodeAnalysis;
    using System;
    using Models;

    /// <summary>A list of fields, for <see cref="FL"/>, with property names of <typeparamref name="T"/> changed to Solr field names.</summary>
    /// <typeparam name="T">The document class.</typeparam>
    public class Fields<[DynamicallyAccessedMembers(DocumentMembers.Document)] T> : FieldsBase where T : SolrEntity<T>
    {
        /// <summary>Creates the list.</summary>
        /// <param name="names">Property names or Solr field names.</param>
        /// <exception cref="ArgumentNullException"><paramref name="names"/> is null.</exception>
        public Fields(params string[] names)
        {
            if (names == null)
            {
                throw new ArgumentNullException(nameof(names));
            }

            Names = new string[names.Length];
            for (var i = 0; i < names.Length; i++)
            {
                Names[i] = GetFieldName(names[i], SolrEntity<T>.Translations);
            }
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return $"{string.Join(",", Names)}";
        }
    }
}