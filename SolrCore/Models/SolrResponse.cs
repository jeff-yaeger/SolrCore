namespace SolrCore.Models
{
    public class SolrResponse<T>
    {
        [SolrFieldName("responseHeader")]
        public ResponseHeader ResponseHeader { get; set; } = new ResponseHeader();

        [SolrFieldName("response")]
        public DocResponse<T> Response { get; set; } = new DocResponse<T>();

        [SolrFieldName("nextCursorMark")]
        public string? NextCursorMark { get; set; }
    }
}