namespace SolrCore.Models
{
    using System;

    public interface ISolrId<TKey> : ISolrDocument<TKey> where TKey : IEquatable<TKey>
    {
        void NewId();
    }
}
