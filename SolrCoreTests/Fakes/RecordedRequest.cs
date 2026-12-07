namespace SolrCoreTests.Fakes
{
    public record RecordedRequest(HttpMethod Method, Uri Uri, string Content);
}
