using Coach.Core.Config;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace Coach.Core.Utils;

public static class LoggingFactory
{
    public static ILoggerFactory CreateLoggerFactory(string? logDir = null, LogLevel level = LogLevel.Information)
    {
        logDir ??= SettingsProvider.AppSupportDir;
        Directory.CreateDirectory(logDir);
        var logFile = Path.Combine(logDir, AppConstants.LogFileName);

        return LoggerFactory.Create(builder =>
        {
            builder
                .SetMinimumLevel(level)
                .AddSimpleConsole(options =>
                {
                    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
                    options.SingleLine = true;
                })
                .AddProvider(new SimpleFileLoggerProvider(logFile));
        });
    }

    public static ILogger<T> CreateLogger<T>(string? logDir = null, LogLevel level = LogLevel.Information)
        => CreateLoggerFactory(logDir, level).CreateLogger<T>();

    private sealed class SimpleFileLoggerProvider : ILoggerProvider
    {
        private readonly string _logFile;

        public SimpleFileLoggerProvider(string logFile) => _logFile = logFile;

        public ILogger CreateLogger(string categoryName) => new SimpleFileLogger(_logFile, categoryName);

        public void Dispose()
        {
        }
    }

    private sealed class SimpleFileLogger : ILogger
    {
        private readonly string _logFile;
        private readonly string _category;
        private static readonly object Gate = new();
        private static readonly string[] NoisyCategories =
        {
            "chromadb", "httpx", "httpcore", "urllib3", "System.Net.Http"
        };

        public SimpleFileLogger(string logFile, string category)
        {
            _logFile = logFile;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel)
        {
            if (NoisyCategories.Any(c => _category.Contains(c, StringComparison.OrdinalIgnoreCase)))
                return logLevel >= LogLevel.Warning;
            return logLevel >= LogLevel.Debug;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var message = formatter(state, exception);
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {logLevel,-8} | {_category} | {message}";
            lock (Gate)
            {
                File.AppendAllText(_logFile, line + Environment.NewLine);
            }
        }
    }
}
