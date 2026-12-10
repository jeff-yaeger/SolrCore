namespace SolrCoreTests.Fakes
{
    using Microsoft.Extensions.Logging;

    public sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<LogMessage> Messages { get; } = new List<LogMessage>();

        public ILogger CreateLogger(string categoryName)
        {
            return new RecordingLogger(Messages);
        }

        public void Dispose()
        {
        }
    }
}
