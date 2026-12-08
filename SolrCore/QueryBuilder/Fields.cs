namespace SolrCore.QueryBuilder
{
    using System;

    /// <summary>A list of fields, for <see cref="FL"/>. Property names are changed to Solr field names when the search is built.</summary>
    public class Fields : FieldsBase
    {
        /// <summary>Creates the list.</summary>
        /// <param name="names">Property names or Solr field names.</param>
        /// <exception cref="ArgumentNullException"><paramref name="names"/> is null.</exception>
        public Fields(params string[] names)
        {
            Names = names ?? throw new ArgumentNullException(nameof(names));
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            for (var i = 0; i < Names.Length; i++)
            {
                Names[i] = GetFieldName(Names[i], dto.Translations);
            }

            dto.Sb.Append($"{string.Join(",", Names)}");
        }
    }
}