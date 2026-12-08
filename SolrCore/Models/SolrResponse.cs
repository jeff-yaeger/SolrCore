namespace SolrCore.Models
{
    using Facets;

    public class SolrResponse<T>
    {
        [SolrFieldName("responseHeader")]
        public ResponseHeader ResponseHeader { get; set; } = new ResponseHeader();

        [SolrFieldName("response")]
        public DocResponse<T> Response { get; set; } = new DocResponse<T>();

        [SolrFieldName("nextCursorMark")]
        public string? NextCursorMark { get; set; }

        [SolrFieldName("facets")]
        public FacetResults Facets { get; set; } = new FacetResults();
    }
}