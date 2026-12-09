namespace SolrCore.Models
{
    using System;

    /// <summary>A document with an id, which deletes need.</summary>
    /// <typeparam name="TKey">The type of the id.</typeparam>
    public interface ISolrDocument<TKey> where TKey : IEquatable<TKey>
    {
        /// <summary>The document's unique key in Solr.</summary>
        TKey Id { get; set; }
    }
}
