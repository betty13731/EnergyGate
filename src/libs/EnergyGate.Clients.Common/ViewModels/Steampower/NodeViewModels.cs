using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Steampower;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Базовое представление узла дерева шаблона или рабочего расчета.</summary>
public abstract partial class NodeViewModel : ViewModelBase
{
    protected NodeViewModel(NodeModel model)
    {
        Model = model;
        treeLevel = model.Level;
        Children = new ObservableCollection<NodeViewModel>(model.Children.Select(CreateNode));
    }

    public NodeModel Model { get; }
    public ObservableCollection<NodeViewModel> Children { get; }
    public bool HasChildren => Children.Count > 0;
    private int treeLevel;
    public int TreeLevel { get => treeLevel; private set => SetProperty(ref treeLevel, value); }
    internal void SetTreeLevel(int value) => TreeLevel = value;
    private bool isSelected;
    public bool IsSelected
    {
        get => isSelected;
        set
        {
            if (!SetProperty(ref isSelected, value) || !value) return;
            WeakReferenceMessenger.Default.Send(new NodeSelectedMessage(this));
        }
    }
    private bool isExpanded;
    public bool IsExpanded { get => isExpanded; set => SetProperty(ref isExpanded, value); }
    [RelayCommand]
    private void ToggleExpansion()
    {
        if (HasChildren) IsExpanded = !IsExpanded;
    }
    public int Id => Model.Id;
    public bool IsDocumentRoot => Id == 0;
    public IReadOnlyList<EnergyGate.Core.BusinessLogic.Contracts.PointStateAuditRow> AuditRows { get; internal set; } = [];
    public bool AuditBeforeReplacement { get; internal set; }
    public virtual string AuditIdentity => DocId is DocumentType.Points or DocumentType.None
        ? IdAddressDisplay : IsPoint ? $"{Id} • {TypeIdDisplay}" : Id.ToString();
    public string AuditTitle => AuditBeforeReplacement ? "Сверка с архивом до замены" : "Сверка с архивом";
    public bool HasAuditDifferences => AuditRows.Any(row => row.IsDifference);
    public bool HasAuditChanges => AuditRows.Count > 0;
    public string IdAddressDisplay => $"{Id}/{Address}";
    public int ParentId { get => Model.ParentId; set => SetValue(Model.ParentId, value, v => Model.ParentId = v); }
    public DocumentType DocId => Model.DocId;
    public ObjectType Type
    {
        get => Model.Type;
        set
        {
            if (!SetValue(Model.Type, value, v => Model.Type = v)) return;
            OnPropertyChanged(nameof(TypeLabel));
            OnPropertyChanged(nameof(IsPoint));
            OnPropertyChanged(nameof(IsReportRowEmphasized));
            OnPropertyChanged("SppTemplateDisplayName");
            OnPropertyChanged("PointInfo");
        }
    }
    public string TypeLabel => Model.TypeLabel;
    public bool IsPoint => Type == ObjectType.Point;
    public bool IsReportRowEmphasized => HasChildren || IsPoint;
    public string TypeIdDisplay => Type == ObjectType.Point && (TypeId != 0 || TypeIdT != 0) ? $"{(TypeId != 0 ? TypeId : TypeIdT)}/{Address}" : string.Empty;
    public string ArchivedPointDisplayName => Type == ObjectType.Point
        && !string.IsNullOrWhiteSpace(Model.ArchivePointName)
        && !string.Equals(Name, Model.ArchivePointName, StringComparison.CurrentCultureIgnoreCase)
            ? $"{Name} ({Model.ArchivePointName})"
            : Name;
    public string SppReportName => Type == ObjectType.Point && !string.IsNullOrWhiteSpace(Model.ArchivePointName)
        ? ArchivedPointDisplayName
        : Type == ObjectType.Point && !string.IsNullOrWhiteSpace(Caption) ? Caption : Name;
    public string SppReportCode1C => Type == ObjectType.Point ? string.Empty : Code1C;
    public string CalculationIconSign => Type == ObjectType.Point ? Sign : string.Empty;
    public string Name { get => Model.Name; set { if (SetValue(Model.Name, value, v => Model.Name = v)) { OnPropertyChanged(nameof(DisplayName)); OnPropertyChanged("PointInfo"); OnPropertyChanged("SppTemplateDisplayName"); } } }
    public string Caption { get => Model.Caption; set { if (SetValue(Model.Caption, value, v => Model.Caption = v)) OnPropertyChanged("PointInfo"); } }
    public string Address { get => Model.Address; set { if (SetValue(Model.Address, value, v => Model.Address = v)) OnPropertyChanged("PointInfo"); } }
    public string DisplayName => Model.DisplayName;
    public string Sign { get => Model.Sign; set { if (SetValue(Model.Sign, value, v => Model.Sign = v)) { OnPropertyChanged(nameof(DisplayName)); OnPropertyChanged("SppTemplateDisplayName"); OnPropertyChanged("SppTemplateSuffix"); } } }
    public int TypeId { get => Model.TypeId; set { if (SetValue(Model.TypeId, value, v => Model.TypeId = v)) { OnPropertyChanged("SppTemplateDisplayName"); OnPropertyChanged("PointInfo"); } } }
    public int TypeIdT { get => Model.TypeIdT; set { if (SetValue(Model.TypeIdT, value, v => Model.TypeIdT = v)) { OnPropertyChanged("SppTemplateDisplayName"); OnPropertyChanged("PointInfo"); } } }
    public int DevOrder => Model.DevOrder;
    public string Code1C { get => Model.Code1C; set { if (SetValue(Model.Code1C, value, v => Model.Code1C = v)) { OnPropertyChanged("SppTemplateSuffix"); OnPropertyChanged("SppTemplateDisplayName"); } } }
    public double? Koe { get => Model.Koe; set { if (SetValue(Model.Koe, value, v => Model.Koe = v)) { OnPropertyChanged("SppTemplateDisplayName"); OnPropertyChanged("SppTemplateSuffix"); } } }

    protected abstract NodeViewModel Create(NodeModel model);

    protected bool SetValue<T>(T target, T value, Action<T> assign, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(target, value)) return false;
        assign(value);
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>Добавляет дочерний узел в модель дерева и обновляет состояние представления.</summary>
    public void AddChild(NodeViewModel child)
    {
        if (Children.Contains(child)) return;
        Model.Children.Add(child.Model);
        Children.Add(child);
        OnPropertyChanged(nameof(HasChildren));
        OnPropertyChanged(nameof(IsReportRowEmphasized));
    }

    /// <summary>Удаляет дочерний узел из модели дерева и обновляет состояние представления.</summary>
    public void RemoveChild(NodeViewModel child)
    {
        Model.Children.Remove(child.Model);
        Children.Remove(child);
        OnPropertyChanged(nameof(HasChildren));
        OnPropertyChanged(nameof(IsReportRowEmphasized));
    }

    private static NodeViewModel CreateNode(NodeModel model) => model switch
    {
        TemplateNodeModel template => new TemplateNodeViewModel(template),
        WorkspaceNodeModel workspace => new WorkspaceNodeViewModel(workspace),
        _ => throw new ArgumentException($"Unsupported node type: {model.GetType().Name}")
    };
}

/// <summary>Представляет узел редактируемого шаблона и связанную с ним точку учета.</summary>
public class TemplateNodeViewModel(TemplateNodeModel model) : NodeViewModel(model)
{
    private bool visibleInAudit = true;
    public bool VisibleInAudit { get => visibleInAudit; set => SetProperty(ref visibleInAudit, value); }
    private TemplateNodeModel Template => (TemplateNodeModel)Model;
    private string pointName = string.Empty;
    private string pointAddress = model.Address;
    public override string AuditIdentity => IsPoint
        ? $"{Id} • {(TypeId != 0 ? TypeId : TypeIdT)}/{PointAddress}" : Id.ToString();
    public string SppTemplateDisplayName => Template.SppTemplateDisplayName;
    public string PointInfo
    {
        get
        {
            if (Template.Type != ObjectType.Point) return string.Empty;
            var pointId = Template.TypeId != 0 ? Template.TypeId : Template.TypeIdT;
            var pointName = string.IsNullOrWhiteSpace(PointName)
                || string.Equals(Name, PointName, StringComparison.CurrentCultureIgnoreCase)
                    ? string.Empty
                    : $", {PointName}";
            var caption = string.IsNullOrWhiteSpace(Template.Caption) ? string.Empty : $" {Template.Caption}";
            return $"[ID/CA:{pointId}/{PointAddress}{pointName}{caption}]";
        }
    }
    public string SppTemplateSuffix => Template.SppTemplateSuffix;
    public string TemplateViewText => $"{Name}{(string.IsNullOrEmpty(PointInfo) ? string.Empty : $" {PointInfo}")}{SppTemplateSuffix}{(IsDocumentRoot ? string.Empty : $"    Type: {Type} | Node: {Id} | Parent: {ParentId}")}";
    public string PointName
    {
        get => pointName;
        set
        {
            if (SetProperty(ref pointName, value)) OnPropertyChanged(nameof(PointInfo));
        }
    }
    public string PointAddress
    {
        get => pointAddress;
        set
        {
            if (SetProperty(ref pointAddress, value))
            {
                OnPropertyChanged(nameof(PointInfo));
                OnPropertyChanged(nameof(AuditIdentity));
            }
        }
    }
    protected override NodeViewModel Create(NodeModel child) => new TemplateNodeViewModel((TemplateNodeModel)child);
}

/// <summary>Представляет расчетный узел с показаниями и производными значениями.</summary>
public class WorkspaceNodeViewModel(WorkspaceNodeModel model) : NodeViewModel(model)
{
    private WorkspaceNodeModel Workspace => (WorkspaceNodeModel)Model;
    public DataType Data => Workspace.Data;
    public double? Ap1 => Workspace.Ap1;
    public double? Ap2 => Workspace.Ap2;
    public double? Ap3 => Workspace.Ap3;
    public double? ApC => Workspace.ApC;
    public double? Cnst => Workspace.Cnst;
    public double? Klf => Workspace.Klf;
    public string Auto => Workspace.Auto;
    public string ComPort => Workspace.ComPort;
    public double? SppDetailValue => Workspace.SppDetailValue;
    public double? SppTotalValue => Workspace.SppTotalValue;
    public double? TotalValue => Workspace.TotalValue;
    public double? Ap => Workspace.Ap;
    public double? ApPPlus => Workspace.ApPPlus;
    public double? ApPMinus => Workspace.ApPMinus;
    public double? BalP => Workspace.BalP;
    public double? Coefficient { get => Workspace.Coefficient; set => SetValue(Workspace.Coefficient, value, v => Workspace.Coefficient = v); }
    public double? UnifiedValue => Ap is double value ? Math.Abs(value) : null;
    public double? UnifiedFactor => IsPoint && Coefficient != 1 ? Coefficient : null;
    public double? CalculationCoefficient => Type == ObjectType.Point && Coefficient.GetValueOrDefault() != 0 ? Coefficient : null;
    public double? Accounting { get => Workspace.Accounting; set => SetValue(Workspace.Accounting, value, v => Workspace.Accounting = v); }
    public double? StartReading => Data == DataType.Power ? Ap2 : Ap1;
    public double? EndReading => Data == DataType.Power ? Ap3 : Ap2;
    private bool savingStart;
    private bool savingValue;
    public bool IsSavingReading => savingStart || savingValue;
    public double? InputReading => Data == DataType.Energy ? EndReading : Accounting;
    public double? PowerInputReading => Data == DataType.Power ? Accounting : null;

    internal void ApplyInputSnapshot(WorkspaceNodeViewModel source)
    {
        var next = source.Workspace;
        Name = next.Name;
        Caption = next.Caption;
        Address = next.Address;
        Workspace.Data = next.Data;
        Workspace.Auto = next.Auto;
        Workspace.ComPort = next.ComPort;
        Workspace.Klf = next.Klf;
        Workspace.Ap1 = next.Ap1;
        Workspace.Ap2 = next.Ap2;
        Workspace.Ap3 = next.Ap3;
        Workspace.ApC = next.ApC;
        Workspace.Cnst = next.Cnst;
        Workspace.Accounting = next.Accounting;
        Workspace.Coefficient = next.Coefficient;
        AuditRows = source.AuditRows;
        AuditBeforeReplacement = source.AuditBeforeReplacement;
        foreach (var property in new[]
        {
            nameof(Data), nameof(DataShort), nameof(Auto), nameof(ComPort), nameof(Klf),
            nameof(Ap1), nameof(Ap2), nameof(Ap3), nameof(ApC), nameof(Cnst),
            nameof(Accounting), nameof(Coefficient), nameof(StartReading), nameof(EndReading),
            nameof(InputReading), nameof(PowerInputReading), nameof(MeterConsumption),
            nameof(KlfConsumption), nameof(CalculatedConsumption), nameof(ArchiveProfile),
            nameof(Difference), nameof(IdAddressDisplay), nameof(AuditRows),
            nameof(AuditBeforeReplacement), nameof(HasAuditChanges), nameof(HasAuditDifferences), nameof(AuditTitle)
        }) OnPropertyChanged(property);
    }
    public bool CanEditReading(string? column) => Auto == "w" && (Data, column) switch
    {
        (DataType.Energy, nameof(StartReading)) => !savingStart,
        (DataType.Energy, nameof(EndReading)) or (DataType.Power, nameof(Accounting)) => !savingValue,
        _ => false
    };

    public Task<bool> SaveReadingAsync(ReportPeriod period, string? text,
        Func<SteampowerSaveInputRequest, Task<bool>> save) =>
        SaveReadingAsync(period, Data == DataType.Energy ? nameof(EndReading) : nameof(Accounting), text, save);

    public async Task<bool> SaveReadingAsync(ReportPeriod period, string column, string? text,
        Func<SteampowerSaveInputRequest, Task<bool>> save)
    {
        if (!CanEditReading(column) || string.IsNullOrWhiteSpace(text) || text.Trim() == "-")
            return false;
        if (!double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            throw new FormatException("Введите числовое показание.");
        var isStart = column == nameof(StartReading);
        if (value == (isStart ? StartReading : InputReading))
            return false;

        var dates = period.GetInputDates();
        var date = isStart ? dates.Start : Data == DataType.Energy ? dates.End : dates.Power;
        if (isStart) savingStart = true;
        else savingValue = true;
        try
        {
            if (!await save(new SteampowerSaveInputRequest(Id, date, value, Data)))
                throw new InvalidOperationException("Нет подтверждения записи в БД.");

            if (Data == DataType.Energy)
            {
                if (isStart) Workspace.Ap1 = value;
                else Workspace.Ap2 = value;
                Accounting = KlfConsumption ?? 0;
                OnPropertyChanged(isStart ? nameof(Ap1) : nameof(Ap2));
                OnPropertyChanged(column);
                OnPropertyChanged(nameof(MeterConsumption));
                OnPropertyChanged(nameof(KlfConsumption));
            }
            else
            {
                Accounting = value;
                OnPropertyChanged(nameof(PowerInputReading));
                OnPropertyChanged(nameof(ArchiveProfile));
                OnPropertyChanged(nameof(Difference));
            }
            if (!isStart) OnPropertyChanged(nameof(InputReading));
            OnPropertyChanged(nameof(CalculatedConsumption));
            return true;
        }
        finally
        {
            if (isStart) savingStart = false;
            else savingValue = false;
        }
    }
    public double? MeterConsumption => Data switch
    {
        DataType.Power when Ap2.HasValue && Ap3.HasValue => Ap3.Value - Ap2.Value,
        DataType.Energy when Ap1.HasValue && Ap2.HasValue => Ap2.Value - Ap1.Value,
        _ => null
    };
    public double? KlfConsumption => StartReading.HasValue && EndReading.HasValue
        ? (EndReading.Value - StartReading.Value) * (Klf ?? 1)
        : null;
    public double? ArchiveProfile => Data == DataType.Power ? Accounting : null;
    public double? Difference
    {
        get
        {
            if (Data != DataType.Power || !KlfConsumption.HasValue || !ArchiveProfile.HasValue) return null;
            var difference = KlfConsumption.Value - ArchiveProfile.Value;
            return difference == 0 ? null : difference;
        }
    }
    public double? CalculatedConsumption => Accounting.HasValue && Coefficient.HasValue
        ? Accounting.Value * Coefficient.Value
        : null;
    public string DataShort => Data switch
    {
        DataType.Power => "арх",
        DataType.Energy => "сч",
        _ => string.Empty
    };
    public string SppTemplateDisplayName => Workspace.SppTemplateDisplayName;
    protected override NodeViewModel Create(NodeModel child) => new WorkspaceNodeViewModel((WorkspaceNodeModel)child);

}

/// <summary>Сообщает о выбранном пользователем узле Steampower.</summary>
        public record NodeSelectedMessage(NodeViewModel? Node);
