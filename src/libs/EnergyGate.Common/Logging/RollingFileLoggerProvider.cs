using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using EnergyGate.Common.Options;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Common.Logging;

public sealed class RollingFileLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private const string DefaultOutputTemplate = "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";
    private readonly LoggerOptions options;
    private readonly Channel<FileLogEntry>? fileQueue;
    private readonly Task? fileWriterTask;
    private readonly object fileLock = new();
    private IExternalScopeProvider scopeProvider = new LoggerExternalScopeProvider();
    private StreamWriter? writer;
    private string? currentFilePath;
    private Exception? fileWriteFailure;
    private int disposed;

    public RollingFileLoggerProvider(LoggerOptions options)
    {
        this.options = options;

        if (options.RetainedFileCountLimit is <= 0)
            throw new ArgumentOutOfRangeException(nameof(options.RetainedFileCountLimit));

        if (options.EnableFile && options.UseAsyncFile)
        {
            fileQueue = Channel.CreateBounded<FileLogEntry>(new BoundedChannelOptions(4096)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });
            fileWriterTask = Task.Run(WriteQueuedLogsAsync);
        }
    }

    public ILogger CreateLogger(string categoryName) => new RollingFileLogger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider)
        => this.scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        fileQueue?.Writer.TryComplete();
        fileWriterTask?.GetAwaiter().GetResult();

        lock (fileLock)
        {
            writer?.Dispose();
            writer = null;
        }

        if (Volatile.Read(ref fileWriteFailure) is { } failure)
            throw new IOException("The log file provider failed to write a log entry.", failure);
    }

    private IDisposable? BeginScope<TState>(TState state) where TState : notnull
        => scopeProvider.Push(state);

    private bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    private void Write(LogEntry entry)
    {
        if (Volatile.Read(ref disposed) != 0)
            throw new ObjectDisposedException(nameof(RollingFileLoggerProvider));

        string line = Format(entry);
        if (options.EnableConsole)
            Console.WriteLine(line);

        if (!options.EnableFile)
            return;

        if (Volatile.Read(ref fileWriteFailure) is { } failure)
            throw new IOException("The log file provider failed to write a log entry.", failure);

        if (fileQueue is null)
        {
            WriteFile(entry.Timestamp, line);
            return;
        }

        try
        {
            var fileEntry = new FileLogEntry(entry.Timestamp, line);
            if (!fileQueue.Writer.TryWrite(fileEntry))
                fileQueue.Writer.WriteAsync(fileEntry)
                    .AsTask()
                    .GetAwaiter()
                    .GetResult();
        }
        catch (ChannelClosedException exception)
        {
            throw new IOException("The log file queue is no longer available.", Volatile.Read(ref fileWriteFailure) ?? exception);
        }
    }

    private async Task WriteQueuedLogsAsync()
    {
        try
        {
            await foreach (FileLogEntry entry in fileQueue!.Reader.ReadAllAsync())
                WriteFile(entry.Timestamp, entry.Line);
        }
        catch (Exception exception)
        {
            Interlocked.CompareExchange(ref fileWriteFailure, exception, null);
            fileQueue!.Writer.TryComplete(exception);
        }
    }

    private void WriteFile(DateTimeOffset timestamp, string line)
    {
        lock (fileLock)
        {
            string path = Path.GetFullPath(GetFilePath(timestamp));
            bool rolled = !string.Equals(path, currentFilePath, StringComparison.OrdinalIgnoreCase);
            if (rolled)
            {
                writer?.Dispose();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false))
                {
                    AutoFlush = true
                };
                currentFilePath = path;
            }

            writer!.WriteLine(line);
            if (rolled && options.RetainedFileCountLimit is int retainedFileCountLimit)
                RemoveExpiredFiles(path, retainedFileCountLimit);
        }
    }

    private string GetFilePath(DateTimeOffset timestamp)
    {
        string configuredPath = string.IsNullOrWhiteSpace(options.LogFileUrl) ? "logs/log-.txt" : options.LogFileUrl;
        string? rollingSuffix = GetRollingSuffix(timestamp, options.FileRollingInterval);
        if (rollingSuffix is null)
            return configuredPath;

        string directory = Path.GetDirectoryName(configuredPath) ?? string.Empty;
        string fileName = Path.GetFileNameWithoutExtension(configuredPath) + rollingSuffix + Path.GetExtension(configuredPath);
        return Path.Combine(directory, fileName);
    }

    private static string? GetRollingSuffix(DateTimeOffset timestamp, string? interval)
    {
        if (string.Equals(interval, "Infinite", StringComparison.OrdinalIgnoreCase))
            return null;

        string format = interval?.ToLowerInvariant() switch
        {
            "year" => "yyyy",
            "month" => "yyyyMM",
            "hour" => "yyyyMMddHH",
            "minute" => "yyyyMMddHHmm",
            _ => "yyyyMMdd"
        };

        return timestamp.ToString(format, CultureInfo.InvariantCulture);
    }

    private void RemoveExpiredFiles(string currentPath, int retainedFileCountLimit)
    {
        string basePath = Path.GetFullPath(string.IsNullOrWhiteSpace(options.LogFileUrl) ? "logs/log-.txt" : options.LogFileUrl);
        string directory = Path.GetDirectoryName(currentPath)!;
        string filePattern = Path.GetFileNameWithoutExtension(basePath) + "*" + Path.GetExtension(basePath);
        IEnumerable<string> files = Directory.EnumerateFiles(directory, filePattern)
            .OrderByDescending(path => string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(File.GetLastWriteTimeUtc)
            .Skip(retainedFileCountLimit);

        foreach (string file in files)
            File.Delete(file);
    }

    private string Format(LogEntry entry)
    {
        string template = string.IsNullOrWhiteSpace(options.OutputTemplate) ? DefaultOutputTemplate : options.OutputTemplate;
        string level = entry.Level switch
        {
            LogLevel.Trace => "VRB",
            LogLevel.Debug => "DBG",
            LogLevel.Information => "INF",
            LogLevel.Warning => "WRN",
            LogLevel.Error => "ERR",
            LogLevel.Critical => "FTL",
            _ => "NON"
        };
        string eventId = entry.EventId.Name ?? entry.EventId.Id.ToString(CultureInfo.InvariantCulture);

        return template
            .Replace("{Timestamp:yyyy-MM-dd HH:mm:ss}", entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{Level:u3}", level, StringComparison.Ordinal)
            .Replace("{Message:lj}", entry.Message, StringComparison.Ordinal)
            .Replace("{Exception}", entry.Exception ?? string.Empty, StringComparison.Ordinal)
            .Replace("{NewLine}", Environment.NewLine, StringComparison.Ordinal)
            .Replace("{SourceContext}", entry.Category, StringComparison.Ordinal)
            .Replace("{EventId}", eventId, StringComparison.Ordinal)
            .Replace("{Scope}", entry.Scope, StringComparison.Ordinal);
    }

    private sealed record LogEntry(DateTimeOffset Timestamp, LogLevel Level, string Category, EventId EventId, string Message, string? Exception, string Scope);
    private sealed record FileLogEntry(DateTimeOffset Timestamp, string Line);

    private sealed class RollingFileLogger(RollingFileLoggerProvider provider, string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            => provider.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => provider.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            ArgumentNullException.ThrowIfNull(formatter);
            var scope = new StringBuilder();
            provider.scopeProvider.ForEachScope(static (value, builder) =>
            {
                if (builder.Length > 0)
                    builder.Append(" => ");
                builder.Append(value);
            }, scope);

            provider.Write(new LogEntry(DateTimeOffset.Now, logLevel, categoryName, eventId, formatter(state, exception), exception?.ToString(), scope.ToString()));
        }
    }
}