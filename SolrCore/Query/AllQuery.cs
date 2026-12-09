namespace SolrCore.Query
{
    using QueryBuilder;

    /// <summary>Matches every document: <c>*:*</c>.</summary>
    public class AllQuery : Query
    {
        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return "*:*";
        }
    }
}