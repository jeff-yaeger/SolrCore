namespace SolrCoreTests.Fakes
{
    using System.Net;

    public class RecordingHttpMessageHandler : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = new List<RecordedRequest>();
        public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;
        public string ResponseContent { get; set; } = "{}";
        public Queue<string> QueuedResponses { get; } = new Queue<string>();
        public Queue<HttpStatusCode> QueuedStatusCodes { get; } = new Queue<HttpStatusCode>();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(request.Method, request.RequestUri!, content));
            var statusCode = QueuedStatusCodes.Count > 0 ? QueuedStatusCodes.Dequeue() : StatusCode;
            return new HttpResponseMessage(statusCode) { Content = new StringContent(QueuedResponses.Count > 0 ? QueuedResponses.Dequeue() : ResponseContent) };
        }
    }
}
