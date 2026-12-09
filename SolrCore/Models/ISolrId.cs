namespace SolrCore.Models
{
    using System;

    /// <summary>A document that can make its own ids, for overwrite protection. See <see cref="SolrRepositoryOptions.UseOverwriteProtection"/>.</summary>
    /// <typeparam name="TKey">The type of the id.</typeparam>
    public interface ISolrId<TKey> : ISolrDocument<TKey> where TKey : IEquatable<TKey>
    {
        /// <summary>Gives the document a new id. Called again if Solr already has a document with it.</summary>
        void NewId();
    }
}
