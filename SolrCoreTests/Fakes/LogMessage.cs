namespace SolrCoreTests.Fakes
{
    using Microsoft.Extensions.Logging;

    public sealed record LogMessage(LogLevel Level, string Text);
}
