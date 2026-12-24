namespace EnergyGate.Common.Enums;

using System.Reflection;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Тип узла расчётного дерева.</summary>
public enum ObjectType
{
    [Description("Объект")]
    Object,
    [Description("Группа")]
    Group,
    [Description("Точка")]
    Point
}

/// <summary>Назначение ветки tree_schema и arch_tree_schema.</summary>
public enum DocumentType
{
    [Description("Не задано")]
    None = 0,
    [Description("Точки учета")]
    Points = 100000,
    [Description("Шаблон баланса, подстанции")]
    BalanceTemplate = 200000,
    [Description("Шаблон СПП")]
    SppTemplate = 300000,
    [Description("Итоги баланса")]
    BalanceTotal = 400000
}

/// <summary>Расчётный смысл знака узла дерева.</summary>
[JsonConverter(typeof(TreeSignJsonConverter))]
public enum TreeSign
{
    [Description("")]
    None,
    [Description("+")]
    Plus,
    [Description("-")]
    Minus,
    [Description("__")]
    Reference,
    [Description("?")]
    Other
}

/// <summary>Сериализует знак дерева стабильными JSON-токенами, принимая прежние коды.</summary>
public sealed class TreeSignJsonConverter : JsonConverter<TreeSign>
{
    public override bool HandleNull => true;

    public override TreeSign Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return TreeSign.None;
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("Знак дерева должен быть строковым enum-токеном.");

        return reader.GetString().ToTreeSign();
    }

    public override void Write(Utf8JsonWriter writer, TreeSign value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value switch
        {
            TreeSign.None => "none",
            TreeSign.Plus => "plus",
            TreeSign.Minus => "minus",
            TreeSign.Reference => "reference",
            TreeSign.Other => "other",
            _ => throw new JsonException($"Неизвестное значение знака дерева: {value}.")
        });
}

/// <summary>Преобразует значения перечислений в локализованные подписи.</summary>
public static class EnumExtensions
{
    /// <summary>Возвращает DescriptionAttribute или имя значения перечисления.</summary>
    public static string GetDescription(this Enum value) =>
        value.GetType().GetField(value.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description
        ?? value.ToString();

    /// <summary>Преобразует знаки БД и отображаемые символы в единый тип дерева.</summary>
    public static TreeSign ToTreeSign(this string? value) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" or "none" => TreeSign.None,
        "+" or "in" or "plus" => TreeSign.Plus,
        "-" or "out" => TreeSign.Minus,
        "__" or "spr" or "reference" => TreeSign.Reference,
        "minus" => TreeSign.Minus,
        "other" => TreeSign.Other,
        _ => TreeSign.Other
    };

    /// <summary>Возвращает знак в виде символа интерфейса.</summary>
    public static string ToDisplaySign(this TreeSign sign) => sign.GetDescription();

    /// <summary>Возвращает знак в виде существующего кода базы данных.</summary>
    public static string? ToDatabaseSign(this TreeSign sign) => sign switch
    {
        TreeSign.Plus => "in",
        TreeSign.Minus => "out",
        TreeSign.Reference => "spr",
        TreeSign.Other => "other",
        _ => null
    };
}

/// <summary>Reporting archive period persisted as m, d1 or d2.</summary>
public enum ArchivePeriod
{
   
    [Description("Первая декада")]
    FirstDecade,
    [Description("Вторая декада")]
    SecondDecade,
    [Description("Месяц")]
    Monthly
}

/// <summary>Источник расчётных данных точки учёта.</summary>
public enum DataType
{
    [Description("Не задано")]
    None,
    [Description("Мощность")]
    Power,
    [Description("Энергия")]
    Energy
}

/// <summary>Структура, используемая для формирования расчёта.</summary>
public enum CalculationStructureChoice
{
    [Description("Пересчитать по текущему шаблону")]
    CurrentTree,
    [Description("Пересчитать по структуре архива")]
    ArchivedTree,
    [Description("Показать сохранённый расчёт без пересчёта")]
    StoredArchive
}

/// <summary>Режим опроса устройств.</summary>
public enum PollMode
{
    None,
    Mercury201_ZU,
    Test,
    All
}

/// <summary>Тип интервала запуска опроса.</summary>
public enum Intervals
{
    Cycled = -1,
    Timered = 15
}
/// <summary>Смещение расписания опроса архивных данных.</summary>
public enum TimerPolling
{
    PowerFirst = 11,
    PowerSecond = 26,
    PowerThird = 41,
    Energy = 56
}
/// <summary>Состояние устройства, сервиса или операции.</summary>
public enum Status
{
    Unknown,
    Success,
    TimedOut,
    NotFound,
    Found,
    IsPolling,
    Failed,
    Initialized,
    IsRunning,
    Stopped,
    Waited
}
/// <summary>Тип элемента устройства в иерархии опроса.</summary>
public enum Unit
{
    None,
    Port,
    Point
}

/// <summary>Тип канала соединения с устройством.</summary>
public enum ConnectFamily
{
    Tcp,
    Serial,
    None
}
/// <summary>Семейство виртуального порта.</summary>
public enum PortsFamily
{
    UNKNOWN,
    MOXA,
    USR,
    WB,
    MOXA1,
    MOXA2
}
/// <summary>Способ доступа клиента опроса к данным устройств.</summary>
public enum DataMode
{
    Direct,
    WebApi
}

/// <summary>Выбирает набор баз данных для проверки доступности.</summary>
public enum DatabaseAvailabilityScope
{
    Primary,
    All
}
/// <summary>Семейство прибора учета.</summary>
public enum PointsFamily
{
    None,
    Mercury201,
    Mercury230,
    Mercury234,
    SetPsh
}
/// <summary>Команды чтения и управления прибором учета.</summary>
public enum PointCommandType
{
    GetStatus,
    SetPassword,
    GetSerialNumber,
    GetInfo,
    DeviceDate,
    VariantIspoln,
    KoeTransform,
    TimeIntegr,
    DisableInit,
    CountsEnergy,
    InstantEnergy,
    U1Energy,
    CurrentPointer,
    ReadFromMemory
}
/// <summary>Тип операции доступа к данным прибора.</summary>
public enum DbCommandType
{
    None = 0,
    UpdateInstant,
    InsertEnergy,
    InsertVoltage,
    InsertError,
    InsertPower,
    InsertInquiry,
    PowerHistorySproc,
    UpdateEnergy,
    UpdatePower
}

public enum ReportProvider
{
    Pdf,
    Excel
}

public enum ReportCellAlignment
{
    Left,
    Center,
    Right
}

public enum PortCoordinatesAction
{
    SetSchematic,
    ClearSchematic
}

/// <summary>Вид события, публикуемого бизнес-сценарием по мере выполнения расчёта.</summary>
public enum SteampowerCalculationProgressKind
{
    /// <summary>Начался новый этап.</summary>
    StageStarted,
    /// <summary>Этап завершён.</summary>
    StageCompleted,
    /// <summary>Этап завершился ошибкой.</summary>
    StageFailed,
    /// <summary>Информационное сообщение сценария.</summary>
    Message,
    /// <summary>Сценарий остановлен без результата, например после отказа пользователя.</summary>
    Stopped
}

/// <summary>Идентификаторы страниц Avalonia-клиента.</summary>
public enum PagesEnum
{
    HomePage = 1,
    AboutPage = 2,
    SplashPage = 3,
    ThemeSettingsPage = 4,
    TextInputDialogPage = 5,
    ConverterUsagePage = 6,
    TaskDialogPage = 7,
    ProgressRingPage = 8
}

public enum WorkspaceTab
{
    Calculation = 0,
    SppReport = 1,
    Totals = 2,
    Points = 3,
    Input = 4,
    Templates = 5,
    Ports = 6,
    UnifiedBalance = 7
}
