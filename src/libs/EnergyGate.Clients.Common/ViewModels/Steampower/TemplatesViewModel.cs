using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Formatting.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Управляет просмотром и редактированием шаблонов баланса и СПП.</summary>
public partial class TemplatesViewModel : WorkspaceViewModel
{
    private readonly IReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly ITemplateNodeEditorService templateNodeEditorDialogService;
    private readonly IReportPreviewService reportPreviewService;

    public TemplatesViewModel(MainViewModel owner, IReportExportService excelExportService, IReportFileDialogService saveDialogService, ITemplateNodeEditorService templateNodeEditorDialogService, IReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.templateNodeEditorDialogService = templateNodeEditorDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    [ObservableProperty] private IReadOnlyList<TemplateNodeViewModel> templateRoots = [];
    [ObservableProperty] private int selectedPointId;
    public IReadOnlyList<WorkspaceNodeViewModel> PointOptions => Owner.PointOptions;
    public bool IsSppSelected => Owner.SelectedNode is { DocId: DocumentType.SppTemplate };
    public string ExportName => IsSppSelected ? "Шаблон СПП" : "Шаблон баланса";
    public IEnumerable<NodeViewModel> SelectedTemplateNodes => GetDocumentRoot(Owner.SelectedNode?.DocId ?? DocumentType.None)?.Children ?? [];
    public IReadOnlyList<(string Header, double Width)> ReportColumns { get; } =
    [
        ("ID", 55), ("Родитель", 70), ("Содержание", 300), ("Тип", 80), ("Знак", 55),
        ("ID/CA", 80), ("type_id_t", 80), ("Код 1С", 80), ("Коэффициент", 85)
    ];
    public IReadOnlyList<IReadOnlyList<string>> ReportRows => SelectedTemplateNodes
        .SelectMany(node => FlattenTemplateReport(node, 0))
        .Select(item => (IReadOnlyList<string>)[
            item.Node.Id.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.ParentId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            $"{new string(' ', item.Level * 3)}{item.Node.Name}{(item.Node is TemplateNodeViewModel template && !string.IsNullOrEmpty(template.PointInfo) ? $" {template.PointInfo}" : string.Empty)}{(item.Node is TemplateNodeViewModel templateNode ? templateNode.SppTemplateSuffix : string.Empty)}",
            item.Node.TypeLabel,
            item.Node.CalculationIconSign switch { "+" => "+", "-" => "−", "__" => "!", _ => string.Empty },
            item.Node.TypeId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.TypeIdT.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.Code1C,
            NumberFormat.Format(item.Node.Koe, 2)
        ])
        .ToList();

    internal void ToggleTreeExpansion()
    {
        var nodes = TemplateRoots.SelectMany(FlattenTemplateNodes).ToList();
        SetTreeExpansion(nodes.Any(node => node.HasChildren && !node.IsExpanded));
    }

    private void SetTreeExpansion(bool expanded)
    {
        foreach (var node in TemplateRoots.SelectMany(FlattenTemplateNodes))
            node.IsExpanded = expanded;
        foreach (var root in TemplateRoots)
            root.IsExpanded = expanded;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportSelectedTemplateAsync()
    {
        try
        {
            var layoutId = IsSppSelected ? "spp-template" : "balance-template";
            if (await SaveAndPreviewAsync(new ReportDocument(layoutId, [CreateReportSheet(ReportRows, TemplateReportPreviewRows)]))) return;
            var filePath = await saveDialogService.SelectFileAsync(ExportName);
            if (filePath is null) return;
            var name = ExportName;
            var nodes = SelectedTemplateNodes.ToList();
            await Task.Run(() => excelExportService.ExportTemplate(filePath, name, nodes));
            Owner.Status = $"Шаблон экспортирован: {filePath}";
        }
        catch (Exception exception)
        {
            Owner.Message = $"Ошибка экспорта шаблона: {exception.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task PreviewSelectedTemplateAsync()
    {
        try
        {
            await reportPreviewService.ShowPreviewWithIconsAsync(ExportName, CompletePrintColumns, CompletePrintRows);
        }
        catch (Exception exception)
        {
            Owner.Message = $"Ошибка предпросмотра/печати шаблона: {exception.Message}";
        }
    }

    private static readonly IReadOnlyList<(string Header, double Width)> CompletePrintColumns =
    [
        ("Содержание", 1000)
    ];

    // Печать включает все дочерние узлы независимо от экранного раскрытия и сохраняет уровень дерева для отступа.
    private IEnumerable<ReportPreviewRow> CompletePrintRows => SelectedTemplateNodes
        .SelectMany(node => FlattenTemplateReport(node, 0))
        .Select(item =>
        {
            var content = item.Node is TemplateNodeViewModel template ? template.TemplateViewText : item.Node.Name;
            return new ReportPreviewRow([content], item.Node.Sign, item.Node.HasChildren, item.Level);
        });

    private IEnumerable<ReportPreviewRow> TemplateReportPreviewRows => SelectedTemplateNodes
        .SelectMany(node => FlattenTemplateReport(node, 0))
        .Select(item => new ReportPreviewRow(
        [
            item.Node.Id.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.ParentId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            $"{item.Node.Name}{(item.Node is TemplateNodeViewModel template && !string.IsNullOrEmpty(template.PointInfo) ? $" {template.PointInfo}" : string.Empty)}{(item.Node is TemplateNodeViewModel templateNode ? templateNode.SppTemplateSuffix : string.Empty)}",
            item.Node.TypeLabel,
            item.Node.CalculationIconSign switch { "+" => "+", "-" => "−", "__" => "!", _ => string.Empty },
            item.Node.TypeId.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.TypeIdT.ToString(System.Globalization.CultureInfo.CurrentCulture),
            item.Node.Code1C,
            NumberFormat.Format(item.Node.Koe, 2)
        ], item.Node.Sign, item.Node.HasChildren, item.Level, IconColumnIndex: 2,
            IsPoint: item.Node.IsPoint, IsEmphasized: item.Node.HasChildren || item.Node.IsPoint));

    private bool CanExport() => !Owner.IsBusy && GetDocumentRoot(Owner.SelectedNode?.DocId ?? DocumentType.None) is not null;

    [RelayCommand(CanExecute = nameof(CanMoveNode))]
    private async Task MoveNodeAsync(NodeMoveRequest? request)
    {
        if (request is null) return;

        await MoveNodeAsync(request.Node, request.NewParent);
    }

    internal async Task MoveNodeAsync(NodeViewModel node, NodeViewModel newParent)
    {
        if (node is not TemplateNodeViewModel || newParent is not TemplateNodeViewModel
            || node.Id == newParent.Id || IsDescendant(newParent, node)) return;

        var treeNodes = TemplateRoots.SelectMany(FlattenNodes).ToList();
        var oldParent = treeNodes.FirstOrDefault(candidate => candidate.Children.Contains(node));
        if (oldParent is null) return;

        Owner.IsBusy = true;
        try
        {
            await Owner.SendRequestAsync<SteampowerMoveTemplateNodeRequest, bool>(new SteampowerMoveTemplateNodeRequest(node.Id, newParent.Id));
            oldParent.RemoveChild(node);
            node.ParentId = newParent.Id;
            newParent.AddChild(node);
            Owner.SelectedNode = node;
            Owner.Status = $"Перемещено: {node.Name}";
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
        }
        finally
        {
            Owner.IsBusy = false;
        }
    }

    private bool CanMoveNode(NodeMoveRequest? request) => !Owner.IsBusy
        && request is not null
        && !request.Node.IsDocumentRoot
        && request.Node.DocId == request.NewParent.DocId;

    private static IEnumerable<NodeViewModel> FlattenNodes(NodeViewModel node) =>
        new[] { node }.Concat(node.Children.SelectMany(FlattenNodes));

    private static bool IsDescendant(NodeViewModel candidate, NodeViewModel ancestor) =>
        ancestor.Children.Any(child => child.Id == candidate.Id || IsDescendant(candidate, child));

    public void Load(IEnumerable<TemplateNodeModel> models)
    {
        var balanceRoot = CreateDocumentRoot(DocumentType.BalanceTemplate, "Баланс, подстанции");
        var sppRoot = CreateDocumentRoot(DocumentType.SppTemplate, "СПП");
        var nodes = models.Select(model => new TemplateNodeViewModel(model)).ToList();
        var byId = nodes.ToDictionary(node => node.Id);
        var roots = nodes.Where(node => node.ParentId == 0).ToList();
        foreach (var node in nodes.Where(node => node.ParentId != 0))
            if (byId.TryGetValue(node.ParentId, out var parent)) parent.AddChild(node);
        foreach (var root in roots)
            (root.DocId == DocumentType.BalanceTemplate ? balanceRoot : sppRoot).AddChild(root);
        sppRoot.IsExpanded = true;
        TemplateRoots = [balanceRoot, sppRoot];
        RefreshPointNames();
    }

    internal void RefreshPointNames()
    {
        var pointsById = PointOptions.ToDictionary(point => point.Id);
        foreach (var node in TemplateRoots.SelectMany(FlattenTemplateNodes).OfType<TemplateNodeViewModel>())
        {
            var pointId = node.TypeId != 0 ? node.TypeId : node.TypeIdT;
            if (pointsById.TryGetValue(pointId, out var point))
            {
                node.PointName = point.Name;
                node.PointAddress = point.Address;
            }
            else
            {
                node.PointName = string.Empty;
                node.PointAddress = node.Address;
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanAddTemplateNode))]
    private Task AddTemplateNodeAsync() => Owner.SelectedNode is { DocId: DocumentType.BalanceTemplate or DocumentType.SppTemplate } selected
        ? AddSelectedTemplateNodeAsync(selected)
        : Task.CompletedTask;

    private bool CanAddTemplateNode() => !Owner.IsBusy
        && Owner.SelectedNode is { DocId: DocumentType.BalanceTemplate or DocumentType.SppTemplate };

    private async Task AddSelectedTemplateNodeAsync(NodeViewModel selected)
    {
        var documentRoot = GetDocumentRoot(selected.DocId);
        var parent = selected.IsDocumentRoot ? documentRoot : FindNode(selected.DocId, selected.ParentId);
        var newParent = selected.IsDocumentRoot || selected.Type == ObjectType.Group ? selected : parent ?? documentRoot;
        var source = selected.IsDocumentRoot ? null : (TemplateNodeModel)selected.Model;
        var draft = await templateNodeEditorDialogService.ShowAsync(source, selected.DocId, PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList(), clearName: true);
        if (draft is null) return;

        var documentType = selected.DocId;
        var parentId = newParent?.IsDocumentRoot == true ? 0 : newParent?.Id ?? 0;
        var nodeId = 0;
        await Owner.RunBusy(async () =>
        {
            var added = await Owner.SendRequestAsync<SteampowerCreateTemplateNodeRequest, TemplateNodeModel?>(new SteampowerCreateTemplateNodeRequest(documentType, parentId,
                selected.IsDocumentRoot ? null : selected.Id, draft.Name, draft.Type, draft.Sign,
                draft.PointId, draft.PointIdT, draft.Koe, draft.Code1C));
            if (added is null) return;
            var node = new TemplateNodeViewModel(added);
            nodeId = node.Id;
            newParent?.AddChild(node);
            RefreshPointNames();
            Owner.SelectedNode = node;
        }, "");
        if (nodeId != 0) Owner.Status = $"Добавлена строка: ID {nodeId}";
    }

    [RelayCommand(CanExecute = nameof(CanEditTemplateNode))]
    private async Task EditTemplateNodeAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        var template = (TemplateNodeModel)selected.Model;
        var edit = await templateNodeEditorDialogService.ShowAsync(template, selected.DocId, PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList());
        if (edit is null) return;
        await SaveTemplateEditAsync(selected, edit);
    }

    private bool CanEditTemplateNode() => !Owner.IsBusy
        && Owner.SelectedNode is TemplateNodeViewModel { IsDocumentRoot: false };

    private static void ApplyEdit(TemplateNodeViewModel node, TemplateNodeEdit edit)
    {
        node.Name = edit.PointName ?? edit.Name;
        node.Type = edit.Type;
        node.Sign = edit.Sign;
        node.Koe = edit.Koe;
        node.Code1C = edit.Code1C;
        if (node.Type == ObjectType.Point)
        {
            node.TypeId = edit.PointId ?? 0;
            node.TypeIdT = edit.PointIdT ?? 0;
            if (edit.PointAddress is not null) node.Address = edit.PointAddress;
            else if (node.TypeId == 0 && node.TypeIdT == 0) node.Address = string.Empty;
            if (edit.PointCaption is not null) node.Caption = edit.PointCaption;
            else if (node.TypeId == 0 && node.TypeIdT == 0) node.Caption = string.Empty;
        }
        else
        {
            node.TypeId = 0;
            node.TypeIdT = 0;
            node.Address = string.Empty;
            node.Caption = string.Empty;
        }
    }

    private async Task SaveTemplateEditAsync(TemplateNodeViewModel node, TemplateNodeEdit edit)
    {
        var original = new TemplateNodeEdit(node.Name, node.Type, node.Sign, node.Koe, node.TypeId, node.TypeIdT,
            null, node.Address, node.Caption, node.Code1C);
        ApplyEdit(node, edit);
        RefreshPointNames();
        try
        {
            await Owner.RunBusy(() => Owner.SendRequestAsync<SteampowerUpdateTemplateNodeRequest, bool>(new SteampowerUpdateTemplateNodeRequest((TemplateNodeModel)node.Model)), $"Сохранено: {node.Name}");
        }
        catch (Exception exception)
        {
            ApplyEdit(node, original);
            RefreshPointNames();
            Owner.Message = exception.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSign))]
    private async Task SignAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        var edit = await templateNodeEditorDialogService.ShowAsync((TemplateNodeModel)selected.Model, selected.DocId,
            PointOptions.Select(point => (WorkspaceNodeModel)point.Model).ToList());
        if (edit is null) return;
        await SaveTemplateEditAsync(selected, edit);
    }

    private bool CanSign() => !Owner.IsBusy
        && Owner.SelectedNode is { IsDocumentRoot: false, DocId: DocumentType.BalanceTemplate or DocumentType.SppTemplate };

    [RelayCommand(CanExecute = nameof(CanSetPoint))]
    private async Task SetPointAsync()
    {
        if (Owner.SelectedNode is not NodeViewModel node || SelectedPointId == 0) return;
        var point = PointOptions.FirstOrDefault(item => item.Id == SelectedPointId);
        if (point is null) return;
        var template = (TemplateNodeModel)node.Model;
        var edit = await templateNodeEditorDialogService.ShowAsync(template, node.DocId,
            PointOptions.Select(item => (WorkspaceNodeModel)item.Model).ToList());
        if (edit is null) return;
        if (node is not TemplateNodeViewModel templateNode) return;
        await SaveTemplateEditAsync(templateNode, edit);
    }

    private bool CanSetPoint() => !Owner.IsBusy
        && IsSppSelected
        && Owner.SelectedNode is { IsDocumentRoot: false, DocId: DocumentType.SppTemplate }
        && SelectedPointId != 0;

    [RelayCommand(CanExecute = nameof(CanDeleteTemplateNode))]
    private async Task DeleteTemplateNodeAsync()
    {
        if (Owner.SelectedNode is not TemplateNodeViewModel selected) return;
        IReadOnlyList<TemplateNodeModel> children;
        try
        {
            children = await Owner.SendRequestAsync<SteampowerGetTemplateNodeChildrenRequest, IReadOnlyList<TemplateNodeModel>>(new SteampowerGetTemplateNodeChildrenRequest(selected.DocId, selected.Id));
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
            return;
        }

        if (children.Count > 0)
        {
            var references = string.Join(Environment.NewLine, children.Select(child => $"ID {child.Id}: {child.Name}"));
            await Owner.CalculationWorkflowDialogService.ShowWarningAsync(
                "Удаление шаблона",
                $"Строка ID {selected.Id} не удалена. На неё ссылаются записи через Parent:{Environment.NewLine}{references}");
            return;
        }

        if (!await Owner.CalculationWorkflowDialogService.ConfirmAsync(
            "Подтверждение удаления",
            $"Строка ID {selected.Id} ({selected.Name}) не имеет дочерних записей и будет удалена. Продолжить?")) return;

        var parent = FindNode(selected.DocId, selected.ParentId) ?? GetDocumentRoot(selected.DocId);
        try
        {
            await Owner.RunBusy(async () =>
            {
                if (!await Owner.SendRequestAsync<SteampowerDeleteTemplateNodeRequest, bool>(new SteampowerDeleteTemplateNodeRequest(selected.DocId, selected.Id))) return;
                parent?.RemoveChild(selected);
                Owner.SelectedNode = parent;
            }, $"Строка удалена: {selected.Name}");
        }
        catch (Exception exception)
        {
            Owner.Message = exception.Message;
            await Owner.CalculationWorkflowDialogService.ShowWarningAsync("Удаление шаблона", exception.Message);
        }
    }

    private bool CanDeleteTemplateNode() => !Owner.IsBusy
        && Owner.SelectedNode is TemplateNodeViewModel { IsDocumentRoot: false };

    internal void RefreshCommandStates()
    {
        AddTemplateNodeCommand.NotifyCanExecuteChanged();
        EditTemplateNodeCommand.NotifyCanExecuteChanged();
        DeleteTemplateNodeCommand.NotifyCanExecuteChanged();
        SignCommand.NotifyCanExecuteChanged();
        SetPointCommand.NotifyCanExecuteChanged();
        MoveNodeCommand.NotifyCanExecuteChanged();
        ExportSelectedTemplateCommand.NotifyCanExecuteChanged();
        PreviewSelectedTemplateCommand.NotifyCanExecuteChanged();
    }

    internal void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(IsSppSelected));
        OnPropertyChanged(nameof(ExportName));
        OnPropertyChanged(nameof(SelectedTemplateNodes));
    }

    partial void OnTemplateRootsChanged(IReadOnlyList<TemplateNodeViewModel> value)
    {
        RefreshCommandStates();
    }

    private TemplateNodeViewModel? GetDocumentRoot(DocumentType documentType) => TemplateRoots.FirstOrDefault(root => root.DocId == documentType);

    private TemplateNodeViewModel? FindNode(DocumentType documentType, int id) =>
        GetDocumentRoot(documentType)?.Children.SelectMany(FlattenTemplateNodes).OfType<TemplateNodeViewModel>().FirstOrDefault(node => node.Id == id);

    private static IEnumerable<NodeViewModel> FlattenTemplateNodes(NodeViewModel node) => new[] { node }.Concat(node.Children.SelectMany(FlattenTemplateNodes));

    private static IEnumerable<(NodeViewModel Node, int Level)> FlattenTemplateReport(NodeViewModel node, int level)
    {
        yield return (node, level);
        foreach (var child in node.Children)
            foreach (var item in FlattenTemplateReport(child, level + 1))
                yield return item;
    }

    private static TemplateNodeViewModel CreateDocumentRoot(DocumentType documentType, string name) => new(new TemplateNodeModel
    {
        DocId = documentType,
        Type = ObjectType.Group,
        Name = name
    });

}
