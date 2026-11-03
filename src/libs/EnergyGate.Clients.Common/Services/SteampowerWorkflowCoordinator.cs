using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Services;

/// <summary>
/// Клиентский адаптер бизнес-сценария расчёта: обрабатывает Messenger-запросы,
/// отображает прогресс и преобразует бизнес-результат в модели клиента.
/// Не объявляется sealed согласно регламенту проекта.
/// </summary>
public class SteampowerWorkflowCoordinator
{
    private readonly ISteampowerClientService _businessService;
    private readonly ISteampowerCalculationWorkflowService _calculationWorkflowService;
    private readonly ICalculationWorkflowDialogService _workflowDialogService;
    private readonly ISteampowerCalculationCache _calculationCache;
    private readonly IMessenger _messenger;

    public SteampowerWorkflowCoordinator(
        ISteampowerClientService businessService,
        ISteampowerCalculationWorkflowService calculationWorkflowService,
        ICalculationWorkflowDialogService workflowDialogService,
        ISteampowerCalculationCache calculationCache,
        IMessenger messenger)
    {
        _businessService = businessService;
        _calculationWorkflowService = calculationWorkflowService;
        _workflowDialogService = workflowDialogService;
        _calculationCache = calculationCache;
        _messenger = messenger;

        _messenger.Register<SteampowerPeriodPrecheckRequest>(this, (_, request) =>
            request.Reply(_businessService.PrecheckPeriodAsync(request.Period)));

        _messenger.Register<SteampowerLoadPeriodRequest>(this, (_, request) =>
            request.Reply(ExecutePeriodLoadAsync(request.Period, request.ForceReload, request.Precheck)));

        _messenger.Register<CheckDatabaseAvailabilityRequest>(this, (_, request) =>
            request.Reply(_businessService.CheckDatabaseAvailabilityAsync()));

        _messenger.Register<SteampowerGetVirtualPortsRequest>(this, (_, request) =>
            request.Reply(_businessService.GetVirtualPortsAsync()));

        _messenger.Register<SteampowerGetPortCountersRequest>(this, (_, request) =>
            request.Reply(_businessService.GetPortCountersAsync(request.PortId)));

        _messenger.Register<SteampowerCheckPortAvailabilityMessage>(this, (_, message) =>
            _ = CheckPortAvailabilityAsync(message));

        _messenger.Register<SteampowerPortCoordinatesRequest>(this, (_, request) =>
            request.Reply(UpdatePortCoordinatesAsync(request)));

        _messenger.Register<ClearCalculationCacheRequest>(this, (_, request) =>
            request.Reply(ClearCalculationCacheAsync()));

        _messenger.Register<SteampowerAuditPointStateRequest>(this, (_, request) =>
            request.Reply(_businessService.AuditArchivePointStateAsync(request.Period)));

        _messenger.Register<SteampowerSaveInputRequest>(this, (_, request) =>
            request.Reply(SaveInputAsync(request.NodeId, request.Date, request.Accounting, request.Data)));

        _messenger.Register<SteampowerSaveArchiveTreeRequest>(this, (_, request) =>
            request.Reply(SaveArchiveTreeAsync(request.Nodes, request.Period)));

        _messenger.Register<SteampowerDeleteArchiveTreeRequest>(this, (_, request) =>
            request.Reply(_businessService.DeleteArchiveTreeAsync(request.Period)));

        _messenger.Register<SteampowerMoveTemplateNodeRequest>(this, (_, request) =>
            request.Reply(MoveTemplateNodeAsync(request.NodeId, request.NewParentId)));

        _messenger.Register<SteampowerCreateTemplateNodeRequest>(this, (_, request) =>
            request.Reply(_businessService.CreateTemplateNodeAsync(
                request.DocumentType, request.ParentId, request.TemplateId, request.Name,
                request.Type, request.Sign, request.PointId, request.PointIdT, request.Koe, request.Code1C)));

        _messenger.Register<SteampowerUpdateTemplateNodeRequest>(this, (_, request) =>
            request.Reply(UpdateTemplateNodeAsync(request.Node)));

        _messenger.Register<SteampowerGetTemplateNodeChildrenRequest>(this, (_, request) =>
            request.Reply(_businessService.GetTemplateNodeChildrenAsync(request.DocumentType, request.NodeId)));

        _messenger.Register<SteampowerDeleteTemplateNodeRequest>(this, (_, request) =>
            request.Reply(_businessService.DeleteTemplateNodeAsync(request.DocumentType, request.NodeId)));
    }

    private async Task<bool> ClearCalculationCacheAsync()
    {
        await _calculationCache.ClearAllAsync(default);
        return true;
    }

    private async Task CheckPortAvailabilityAsync(SteampowerCheckPortAvailabilityMessage message)
    {
        var status = string.IsNullOrWhiteSpace(message.Address)
            ? new ObjectStatus { ObjStatus = Status.Failed, Message = "IP-адрес не задан" }
            : await NetExtensions.GetIPStatus(message.Address);

        _messenger.Send(new SteampowerPortAvailabilityChangedMessage(message.CheckId, message.PortId, status));
    }

    private async Task<bool> UpdatePortCoordinatesAsync(SteampowerPortCoordinatesRequest request)
    {
        switch (request.Action)
        {
            case PortCoordinatesAction.SetGeographic when request.CoordinatesJson is not null:
                await _businessService.UpdatePortCoordinatesAsync(request.PortId, request.CoordinatesJson);
                break;
            case PortCoordinatesAction.ClearGeographic:
                await _businessService.ClearPortGeographicCoordinatesAsync(request.PortId);
                break;
            case PortCoordinatesAction.SetSchematic when request.SchematicCoordinates is not null:
                await _businessService.UpdatePortSchematicCoordinatesAsync(request.PortId, request.SchematicCoordinates);
                break;
            case PortCoordinatesAction.ClearSchematic:
                await _businessService.ClearPortSchematicCoordinatesAsync(request.PortId);
                break;
            case PortCoordinatesAction.SetGeographic:
            case PortCoordinatesAction.SetSchematic:
                throw new InvalidOperationException($"Для операции {request.Action} не переданы координаты.");
            default:
                throw new ArgumentOutOfRangeException(nameof(request.Action), request.Action, "Неизвестная операция с координатами порта.");
        }

        return true;
    }

    /// <summary>Связывает UI-сессию с бизнес-сценарием и возвращает преобразованный результат для клиента.</summary>
    /// <param name="period">Нормализованный период, выбранный для загрузки.</param>
    /// <param name="forceReload">Признак обновления, переданный командой клиента.</param>
    /// <returns>Результат для клиентских представлений либо <see langword="null"/>, если сценарий остановлен.</returns>
    public async Task<SteampowerLoadPeriodResult?> ExecutePeriodLoadAsync(
        ReportPeriod period,
        bool forceReload,
        SteampowerPeriodPrecheckResult precheck)
    {
        SteampowerCalculationWorkflowResult? workflowResult = null;

        await _workflowDialogService.RunAsync(
            $"Формирование расчёта: {period.Label} {period.Date:yyyy-MM-dd}",
            _calculationWorkflowService.Stages,
            precheck,
            async session =>
            {
                var progressSession = new ReportingWorkflowSession(session, _messenger, _calculationWorkflowService.Stages);
                try
                {
                    workflowResult = await _calculationWorkflowService.RunAsync(
                        period,
                        forceReload,
                        session.DeleteArchiveAndCache,
                        session.StructureChoice,
                        session.ConfirmAsync,
                        progressSession.ReportProgress);

                    if (workflowResult is null)
                        return;

                    var summary = GetSummaryMessage(workflowResult);
                    progressSession.StartStage(_calculationWorkflowService.Stages[7]);
                    progressSession.CompleteStage(summary);
                    progressSession.Complete(summary);
                }
                catch (Exception exception)
                {
                    progressSession.ReportFailure(exception.Message);
                    throw;
                }
            });

        if (workflowResult is null)
            return null;

        return _businessService.MapCalculationWorkflowResult(period, workflowResult, GetSummaryMessage(workflowResult));
    }

    private static string GetSummaryMessage(SteampowerCalculationWorkflowResult result) => result.SaveNewArchive
        ? "Расчёт по текущей структуре сформирован, сохранён в архив и открыт на вкладке расчёта подстанции."
        : result.StructureChoice switch
        {
            CalculationStructureChoice.CurrentTree => "Расчёт по текущей структуре tree_schema открыт на вкладке расчёта подстанции; архив не изменён.",
            CalculationStructureChoice.ArchivedTree => "Расчёт переформирован по структуре архива и открыт на вкладке расчёта подстанции; архив не изменён.",
            _ when result.HasDifferences => "Обнаружены расхождения; сохранённый архив показан без пересчёта.",
            _ when result.Warnings > 0 => $"Архивный расчёт открыт без пересчёта; предупреждений по данным точек: {result.Warnings}.",
            _ => "Сохранённый архив совпадает с текущими данными и открыт без пересчёта."
        };

    private async Task<bool> SaveInputAsync(int nodeId, DateTime date, double accounting, DataType data)
    {
        await _businessService.SaveInputAsync(nodeId, date, accounting, data);
        return true;
    }

    private async Task<bool> SaveArchiveTreeAsync(IReadOnlyList<WorkspaceNodeModel> nodes, ReportPeriod period)
    {
        await _businessService.SaveArchiveTreeAsync(nodes, period);
        return true;
    }

    private async Task<bool> MoveTemplateNodeAsync(int nodeId, int newParentId)
    {
        await _businessService.MoveTemplateNodeAsync(nodeId, newParentId);
        return true;
    }

    private async Task<bool> UpdateTemplateNodeAsync(TemplateNodeModel node)
    {
        await _businessService.UpdateTemplateNodeAsync(node);
        return true;
    }

    private class ReportingWorkflowSession(
        ICalculationWorkflowSession inner,
        IMessenger messenger,
        IReadOnlyList<string> stages)
    {
        private int _currentStageIndex = 0;

        public bool DeleteArchiveAndCache => inner.DeleteArchiveAndCache;
        public CalculationStructureChoice StructureChoice => inner.StructureChoice;

        public void ReportProgress(SteampowerCalculationProgress progress)
        {
            _currentStageIndex = progress.StageIndex;
            switch (progress.Kind)
            {
                case SteampowerCalculationProgressKind.StageStarted:
                    StartStage(progress.StageName);
                    break;
                case SteampowerCalculationProgressKind.StageCompleted:
                    CompleteStage(progress.Details);
                    break;
                case SteampowerCalculationProgressKind.StageFailed:
                    ReportFailure(progress.Details);
                    break;
                case SteampowerCalculationProgressKind.Message:
                    AddMessage(progress.Details);
                    break;
                case SteampowerCalculationProgressKind.Stopped:
                    Stop(progress.Details);
                    break;
            }
        }

        public void StartStage(string name)
        {
            inner.StartStage(name);
            messenger.Send(new SteampowerWorkflowProgressMessage(
                name,
                _currentStageIndex,
                stages.Count,
                $"Начало этапа: {name}"));
        }

        public void CompleteStage(string details)
        {
            inner.CompleteStage(details);
            var stageName = _currentStageIndex < stages.Count ? stages[_currentStageIndex] : string.Empty;
            messenger.Send(new SteampowerWorkflowProgressMessage(
                stageName,
                _currentStageIndex,
                stages.Count,
                details,
                IsCompleted: true));
        }

        public void ReportFailure(string details)
        {
            inner.FailStage(details);
            var stageName = _currentStageIndex < stages.Count ? stages[_currentStageIndex] : string.Empty;
            messenger.Send(new SteampowerWorkflowProgressMessage(
                stageName,
                _currentStageIndex,
                stages.Count,
                details,
                IsFailed: true));
        }

        private void AddMessage(string message)
        {
            inner.AddMessage(message);
            ReportMessage(message);
        }

        private void ReportMessage(string message)
        {
            var stageName = _currentStageIndex < stages.Count ? stages[_currentStageIndex] : string.Empty;
            messenger.Send(new SteampowerWorkflowProgressMessage(
                stageName,
                _currentStageIndex,
                stages.Count,
                message));
        }

        private void Stop(string message) => inner.Stop(message);

        public void Complete(string message) => inner.Complete(message);
    }
}
