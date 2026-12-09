namespace SolrCore.Query
{
    using QueryBuilder;

    /// <summary>A clause whose value can be quoted, to match it as a phrase rather than as separate words.</summary>
    public interface IQuote
    {
        /// <summary>Quotes the value from now on, rather than escaping it.</summary>
        void AddQuotes();
        /// <summary>Writes the clause with the value in quotes.</summary>
        /// <param name="dto">Holds the field names to use.</param>
        /// <returns>The Solr text, for example <c>name_s:"red car"</c>.</returns>
        string RenderQuoted(Builder dto);
    }
}