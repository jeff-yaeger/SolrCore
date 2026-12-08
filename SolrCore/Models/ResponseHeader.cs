namespace SolrCore.Models
{
    /// <summary>The header of a Solr response.</summary>
    public class ResponseHeader
    {
        /// <summary>Solr's status. 0 means the request worked.</summary>
        [SolrFieldName("status")]
        public int Status { get; set; }
    }
}