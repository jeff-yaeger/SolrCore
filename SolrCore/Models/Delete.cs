namespace SolrCore.Models
{
    /// <summary>The body of a Solr delete request: <c>{"delete": ...}</c>.</summary>
    public class Delete
    {
        /// <summary>A list of ids, or a <see cref="DeleteQuery"/>.</summary>
        [SolrFieldName("delete")]
        public object? Value { get; set; }
    }
}