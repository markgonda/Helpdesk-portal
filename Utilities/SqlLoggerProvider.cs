using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace PublicTicketSystem.Utilities
{
    // Simple logger provider that captures log messages in-memory for later retrieval.
    public sealed class SqlLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public ILogger CreateLogger(string categoryName) => new SqlLogger(categoryName, _messages);

        public void Dispose() { } 

        public IReadOnlyCollection<string> GetMessages() => _messages.ToArray();

        sealed class SqlLogger : ILogger
        {
            readonly string _category;
            readonly ConcurrentQueue<string> _queue;

            public SqlLogger(string category, ConcurrentQueue<string> queue)
            {
                _category = category;
                _queue = queue;
            }

            public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                try
                {
                    var msg = formatter(state, exception);
                    // Capture only DB command category to reduce noise
                    if (_category?.Contains("Database.Command", StringComparison.OrdinalIgnoreCase) == true || _category?.Contains("Migrations", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        _queue.Enqueue($"[{_category}] {msg}");
                        // Also forward to per-request collector if available
                        try
                        {
                            var collector = SqlDebugCollectorAccessor.Current;
                            collector?.Add(msg);
                        }
                        catch { }
                    }
                }
                catch { }
            }

            sealed class NullScope : IDisposable
            {
                public static NullScope Instance { get; } = new NullScope();
                public void Dispose() { }
            }
        }
    }
}
