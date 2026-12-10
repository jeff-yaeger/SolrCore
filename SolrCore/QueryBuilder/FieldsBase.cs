namespace SolrCore.QueryBuilder
{
    using System;

    /// <summary>A list of fields, for <see cref="FL"/>.</summary>
    public abstract class FieldsBase : Query
    {
        /// <summary>The Solr field names.</summary>
        protected string[] Names;

        /// <summary>Creates the list.</summary>
        /// <param name="names">The field names.</param>
        /// <exception cref="ArgumentNullException"><paramref name="names"/> is null.</exception>
        protected FieldsBase(params string[] names)
        {
            Names = names ?? throw new ArgumentNullException(nameof(names));
        }

        internal bool IncludesEveryField => Array.IndexOf(Names, "*") >= 0;

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }
    }
}