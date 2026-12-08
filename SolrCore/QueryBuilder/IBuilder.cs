namespace SolrCore.QueryBuilder
{
    /// <summary>Something that adds itself to the text of a Solr search.</summary>
    public interface IBuilder
    {
        /// <summary>Adds this to the text being built in <see cref="Builder.Sb"/>.</summary>
        /// <param name="dto">Holds the text being built, and the field names and default queries to use.</param>
        void Build(Builder dto);
    }
}