namespace SolrCore.Query
{
    using QueryBuilder;

    public interface IQuote
    {
        void AddQuotes();
        string RenderQuoted(Builder dto);
    }
}