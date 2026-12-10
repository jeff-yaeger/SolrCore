namespace SolrCoreTests.Fakes
{
    using Microsoft.Extensions.Logging;

    public sealed class RecordingLogger : ILogger
    {
        private readonly List<LogMessage> _messages;

        public RecordingLogger(List<LogMessage> messages)
        {
            _messages = messages;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_messages)
            {
                _messages.Add(new LogMessage(logLevel, formatter(state, exception)));
            }
        }
    }
}
