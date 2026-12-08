namespace SolrCore
{
    using System;
    using System.Net;

    /// <summary>Thrown when Solr answers with an error, or with something that isn't JSON.</summary>
    public class SolrException : Exception
    {
        /// <summary>Creates the exception with Solr's answer.</summary>
        /// <param name="statusCode">The HTTP status Solr returned.</param>
        /// <param name="requestPath">The path of the request, for example <c>solr/items/select</c>.</param>
        /// <param name="solrMessage">Solr's error message, or the text of the page it returned.</param>
        public SolrException(HttpStatusCode statusCode, string requestPath, string solrMessage)
            : base($"Solr returned {(int)statusCode} {statusCode} for {requestPath}: {solrMessage}")
        {
            StatusCode = statusCode;
            RequestPath = requestPath;
            SolrMessage = solrMessage;
        }

        /// <summary>The HTTP status Solr returned.</summary>
        public HttpStatusCode StatusCode { get; }
        /// <summary>The path of the request, for example <c>solr/items/select</c>.</summary>
        public string RequestPath { get; }
        /// <summary>Solr's error message, or the text of the page it returned, cut to 1000 characters.</summary>
        public string SolrMessage { get; }
    }
}
