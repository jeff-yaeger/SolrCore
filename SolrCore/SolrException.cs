namespace SolrCore
{
    using System;
    using System.Net;

    public class SolrException : Exception
    {
        public SolrException(HttpStatusCode statusCode, string requestPath, string solrMessage)
            : base($"Solr returned {(int)statusCode} {statusCode} for {requestPath}: {solrMessage}")
        {
            StatusCode = statusCode;
            RequestPath = requestPath;
            SolrMessage = solrMessage;
        }

        public HttpStatusCode StatusCode { get; }
        public string RequestPath { get; }
        public string SolrMessage { get; }
    }
}
