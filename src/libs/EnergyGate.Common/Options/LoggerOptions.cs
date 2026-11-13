using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Common.Options;

/// <summary>Параметры уровней, форматов и назначений журналирования.</summary>
public class LoggerOptions 
{
    /// <summary>Путь к файлу логов с шаблоном для ротации (например: "logs/log-.txt").</summary>
    public string? LogFileUrl { get; set; } = "logs/log-.txt";

    /// <summary>Включить запись в файл.</summary>
    public bool EnableFile { get; set; } = true;

    /// <summary>Включить вывод в консоль.</summary>
    public bool EnableConsole { get; set; } = true;

    /// <summary>Базовый уровень логирования (используется Microsoft.Extensions.Logging.LogLevel).</summary>
    public LogLevel MinimumLevel { get; set; } = LogLevel.Information;

    /// <summary>Переопределения уровня логирования для отдельных пространств имён/категорий.</summary>
    public IDictionary<string, LogLevel> MinimumLevelOverrides { get; set; } = new Dictionary<string, LogLevel>();

    /// <summary>Интервал ротации файла: Infinite, Year, Month, Day, Hour или Minute.</summary>
    public string FileRollingInterval { get; set; } = "Day";

    /// <summary>Сколько файлов хранить после ротации (null — без ограничения).</summary>
    public int? RetainedFileCountLimit { get; set; } = 14;

    /// <summary>Шаблон вывода с токенами Timestamp, Level, Message, Exception, NewLine, SourceContext, EventId и Scope.</summary>
    public string? OutputTemplate { get; set; } = "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";

    /// <summary>URL сервиса Seq (если используется).</summary>
    public string? SeqUrl { get; set; }

    /// <summary>Записывать файл журнала в фоновом потоке.</summary>
    public bool UseAsyncFile { get; set; } = true;
}
