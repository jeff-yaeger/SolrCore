namespace SolrCore.Models
{
    /// <summary>Deletes by query inside a <see cref="Delete"/>: <c>{"query": ...}</c>.</summary>
    public class DeleteQuery
    {
        /// <summary>The Solr query matching the documents to delete.</summary>
        [SolrFieldName("query")]
        public object? Query { get; set; }
    }
}