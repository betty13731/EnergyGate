using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.ViewModels.Dialogs;

namespace EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;

/// <summary>Вариант прибора, доступный для привязки к узлу шаблона.</summary>
public record TemplatePointOption(int Id, string Name, string Address, string Caption, bool IsMissing = false)
{
    public string DisplayName => Id == 0 ? "(не выбрано)" : IsMissing ? $"ID {Id} (прибор не найден)" : $"{Name} [ID/CA:{Id}/{Address}]";
}

/// <summary>Подписанный тип узла, доступный в редакторе шаблона.</summary>
public record TemplateNodeTypeOption(ObjectType Value, string Name);

/// <summary>Изменения узла шаблона, подтвержденные пользователем.</summary>
public record TemplateNodeEdit(string Name, ObjectType Type, string Sign, double? Koe, int? PointId, int? PointIdT,
    string? PointName, string? PointAddress, string? PointCaption, string Code1C);

/// <summary>Состояние и проверка пользовательского ввода для узла шаблона.</summary>
public partial class TemplateNodeEditorViewModel : DialogViewModelBase
{
    private readonly DocumentType documentType;

    [ObservableProperty] private string name;
    [ObservableProperty] private ObjectType selectedType;
    [ObservableProperty] private string selectedSign;
    [ObservableProperty] private string koeText;
    [ObservableProperty] private string code1C;
    [ObservableProperty] private int? selectedPointId;
    [ObservableProperty] private int? selectedPointIdT;
    [ObservableProperty] private bool isKoeInvalid;

    public IReadOnlyList<TemplateNodeTypeOption> Types { get; } =
        Enum.GetValues<ObjectType>().Select(value => new TemplateNodeTypeOption(value, value.GetDescription())).ToArray();
    public IReadOnlyList<string> Signs { get; }
    public IReadOnlyList<TemplatePointOption> Points { get; }
    public bool ShowPointFields => SelectedType == ObjectType.Point
        && documentType is DocumentType.BalanceTemplate or DocumentType.SppTemplate;

    public TemplateNodeEdit? Edit { get; private set; }

    public TemplateNodeEditorViewModel(
        TemplateNodeModel? node,
        DocumentType documentType,
        IReadOnlyList<WorkspaceNodeModel> points,
        bool clearName = false)
        : this(
            clearName ? string.Empty : node?.Name ?? string.Empty,
            node?.Type ?? ObjectType.Object,
            node?.Sign ?? string.Empty,
            node?.Koe,
            node?.Code1C ?? string.Empty,
            node?.TypeId ?? 0,
            node?.TypeIdT ?? 0,
            documentType,
            points.Select(point => new TemplatePointOption(point.Id, point.Name, point.Address, point.Caption)).ToList())
    {
    }

    public TemplateNodeEditorViewModel(
        string name,
        ObjectType type,
        string sign,
        double? koe,
        string code1C,
        int typeId,
        int typeIdT,
        DocumentType documentType,
        IReadOnlyList<TemplatePointOption> points)
    {
        this.name = name;
        selectedType = type;
        selectedSign = sign;
        koeText = koe?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;
        this.code1C = code1C;
        this.documentType = documentType;
        Signs = documentType == DocumentType.SppTemplate ? ["", "+", "-"] : ["", "+", "-", "__"];

        Title = string.IsNullOrWhiteSpace(name) ? "Добавление строки шаблона" : "Редактирование строки шаблона";
        OkButtonText = "Сохранить";
        CancelButtonText = "Отмена";
        ShowOkButton = true;
        ShowCancelButton = true;
        CanResize = false;

        var pointOptions = new List<TemplatePointOption> { new(0, string.Empty, string.Empty, string.Empty) };
        pointOptions.AddRange(points);
        if (typeId != 0 && pointOptions.All(point => point.Id != typeId))
            pointOptions.Add(new TemplatePointOption(typeId, string.Empty, string.Empty, string.Empty, IsMissing: true));
        if (typeIdT != 0 && pointOptions.All(point => point.Id != typeIdT))
            pointOptions.Add(new TemplatePointOption(typeIdT, string.Empty, string.Empty, string.Empty, IsMissing: true));
        Points = pointOptions;
        selectedPointId = typeId == 0 ? null : typeId;
        selectedPointIdT = typeIdT == 0 ? null : typeIdT;
    }

    /// <summary>Проверяет поля редактора и возвращает подготовленные изменения узла.</summary>
    protected override void Accept()
    {
        double? koe = null;
        if (!string.IsNullOrWhiteSpace(KoeText))
        {
            if (!double.TryParse(KoeText, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsedKoe)
                || !double.IsFinite(parsedKoe))
            {
                IsKoeInvalid = true;
                return;
            }
            koe = parsedKoe;
        }
        IsKoeInvalid = false;

        var point = FindPoint(SelectedPointId);
        var pointT = FindPoint(SelectedPointIdT);
        var namePoint = point ?? pointT;
        Edit = new TemplateNodeEdit(namePoint?.Name ?? Name.Trim(), SelectedType, SelectedSign, koe,
            point?.Id ?? GetSelectedPointId(SelectedPointId), pointT?.Id ?? GetSelectedPointId(SelectedPointIdT),
            namePoint?.Name, namePoint?.Address, namePoint?.Caption, Code1C.Trim());
        Close(true);
    }

    private static int? GetSelectedPointId(int? id) => id > 0 ? id : null;

    private TemplatePointOption? FindPoint(int? id) => SelectedType == ObjectType.Point
        ? Points.FirstOrDefault(point => point.Id == id && point.Id > 0 && !point.IsMissing)
        : null;

    partial void OnSelectedTypeChanged(ObjectType value) => OnPropertyChanged(nameof(ShowPointFields));
    partial void OnNameChanged(string value) => Title = string.IsNullOrWhiteSpace(value) ? "Добавление строки шаблона" : "Редактирование строки шаблона";
    partial void OnKoeTextChanged(string value) => IsKoeInvalid = false;
}
