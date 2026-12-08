namespace SolrCore.Models
{
    using System;

    public interface ISolrDocument<TKey> where TKey : IEquatable<TKey>
    {
        TKey Id { get; set; }
    }
}
