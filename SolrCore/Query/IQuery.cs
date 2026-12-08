namespace SolrCore.Query
{
    using QueryBuilder;

    /// <summary>A piece of a Solr search, such as a clause, a filter or a parameter.</summary>
    public interface IQuery : IBuilder
    {
        /// <summary>Writes the piece as Solr text.</summary>
        /// <param name="dto">Holds the field names and default queries to use.</param>
        /// <returns>The Solr text, for example <c>name_s:red</c>.</returns>
        string Render(Builder dto);
    }
}