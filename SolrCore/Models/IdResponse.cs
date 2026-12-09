namespace SolrCore.Models
{
    using System;

    /// <summary>A document read with only its id.</summary>
    /// <typeparam name="TKey">The type of the id.</typeparam>
    public class IdResponse<TKey> where TKey: IEquatable<TKey>
    {
        /// <summary>The document's id.</summary>
        [SolrFieldName("id")]
        public TKey Id { get; set; } = default!;
    }
}