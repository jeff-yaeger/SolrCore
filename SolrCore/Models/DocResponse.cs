namespace SolrCore.Models
{
    using System.Collections.Generic;

    /// <summary>The documents a search found.</summary>
    /// <typeparam name="T">The class each document is read into.</typeparam>
    public class DocResponse<T>
    {
        /// <summary>How many documents match in all, not just the ones returned.</summary>
        [SolrFieldName("numFound")]
        public long NumFound { get; set; }

        /// <summary>The position of the first document returned.</summary>
        [SolrFieldName("start")]
        public int Start { get; set; }

        /// <summary>False when Solr estimated <see cref="NumFound"/> rather than counting every match.</summary>
        [SolrFieldName("numFoundExact")]
        public bool NumFoundExact { get; set; }

        /// <summary>The documents returned.</summary>
        [SolrFieldName("docs")]
        public List<T> Docs { get; set; } = new List<T>();
    }
}