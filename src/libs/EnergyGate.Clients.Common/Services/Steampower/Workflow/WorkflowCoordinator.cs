using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Services.Steampower;

/// <summary>
/// Клиентский адаптер бизнес-сценария расчёта: обрабатывает Messenger-запросы,
/// отображает прогресс и преобразует бизнес-результат в модели клиента.
/// Не объявляется sealed согласно регламенту проекта.
/// </summary>
public class WorkflowCoordinator
{
    private readonly IClientService _businessService;
    private readonly ISteampowerCalculationWorkflowService _calculationWorkflowService;
    private readonly ICalculationWorkflowDialogService _workflowDialogService;
    private readonly IMessenger _messenger;

    public WorkflowCoordinator(
        IClientService businessService,
        ISteampowerCalculationWorkflowService calculationWorkflowService,
        ICalculationWorkflowDialogService workflowDialogService,
        IMessenger messenger)
    {
        _businessService = businessService;
        _calculationWorkflowService = calculationWorkflowService;
        _workflowDialogService = workflowDialogService;
        _messenger = messenger;

        _messenger.Register<SteampowerPeriodPrecheckRequest>(this, (_, request) =>
            request.Reply(_calculationWorkflowService.PrecheckPeriodAsync(request.Period)));

        _messenger.Register<SteampowerLoadPeriodRequest>(this, (_, request) =>
            request.Reply(ExecutePeriodLoadAsync(request.Period, request.Precheck, request.Publish,
                request.UnifiedCalculation)));

        _messenger.Register<CheckDatabaseAvailabilityRequest>(this, (_, request) =>
            request.Reply(_businessService.CheckDatabaseAvailabilityAsync()));

        _messenger.Register<SteampowerGetVirtualPortsRequest>(this, (_, request) =>
            request.Reply(_businessService.GetVirtualPortsAsync()));

        _messenger.Register<SteampowerGetPortCountersRequest>(this, (_, request) =>
            request.Reply(_businessService.GetPortCountersAsync(request.PortId)));

        _messenger.Register<SteampowerCheckPortsAvailabilityRequest>(this, (_, request) =>
            request.Reply(CheckPortsAvailabilityAsync(request.CheckId)));

        _messenger.Register<SteampowerPortCoordinatesRequest>(this, (_, request) =>
            request.Reply(UpdatePortCoordinatesAsync(request)));

        _messenger.Register<LoadInputWorkspaceRequest>(this, (_, request) =>
            request.Reply(_businessService.LoadInputWorkspaceAsync(request.Period)));

        _messenger.Register<SteampowerSaveInputRequest>(this, (_, request) =>
            request.Reply(SaveInputAsync(request.NodeId, request.Date, request.Accounting, request.Data)));

        _messenger.Register<SetArchiveFrozenRequest>(this, (_, request) =>
            request.Reply(SetArchiveFrozenAsync(request)));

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


    private async Task<bool> SetArchiveFrozenAsync(SetArchiveFrozenRequest request)
    {
        await _calculationWorkflowService.SetArchiveFrozenAsync(request.Period, request.Frozen, CancellationToken.None);
        return request.Frozen;
    }

    private async Task<bool> CheckPortsAvailabilityAsync(Guid checkId)
    {
        await foreach (var result in _businessService.CheckVirtualPortAvailabilityAsync())
            _messenger.Send(new SteampowerPortAvailabilityChangedMessage(checkId, result.PortId, result.Status));

        return true;
    }

    private async Task<bool> UpdatePortCoordinatesAsync(SteampowerPortCoordinatesRequest request)
    {
        await _businessService.ApplyPortCoordinatesAsync(request.PortId, request.Action, request.SchematicCoordinates);

        return true;
    }

    /// <summary>Связывает UI-сессию с бизнес-сценарием и возвращает преобразованный результат для клиента.</summary>
    /// <param name="period">Нормализованный период, выбранный для загрузки.</param>
    /// <returns>Результат для клиентских представлений либо <see langword="null"/>, если сценарий остановлен.</returns>
    public async Task<SteampowerLoadPeriodResult?> ExecutePeriodLoadAsync(
        ReportPeriod period,
        SteampowerPeriodPrecheckResult precheck,
        bool publish,
        bool unifiedCalculation = false)
    {
        SteampowerCalculationWorkflowResult? workflowResult = null;
        var operationPublishes = publish;

        await _workflowDialogService.RunAsync(
            $"{(publish && precheck.HasArchiveInDatabase ? "Выбор действия" : publish ? "Расчёт и сохранение" : "Открытие архива")}: {period.Label} {period.Date:yyyy-MM-dd}",
            _calculationWorkflowService.Stages,
            precheck,
            publish,
            async session =>
            {
                operationPublishes = publish && session.StructureChoice != CalculationStructureChoice.StoredArchive;
                var progressSession = new ReportingWorkflowSession(
                    session, _messenger, _calculationWorkflowService.Stages, operationPublishes);
                try
                {
                    workflowResult = await _calculationWorkflowService.RunAsync(
                        period,
                        operationPublishes,
                        session.StructureChoice,
                        progressSession.ReportProgress,
                        session.CancellationToken,
                        unifiedCalculation);
                }
                catch (OperationCanceledException) when (session.CancellationToken.IsCancellationRequested)
                {
                    progressSession.Stop("Операция отменена.");
                }
                catch (Exception exception)
                {
                    progressSession.ReportFailure(exception.Message);
                    throw;
                }
            });

        if (workflowResult is null)
            return null;

        return _businessService.MapCalculationWorkflowResult(period, workflowResult,
            GetSummaryMessage(workflowResult, operationPublishes));
    }

    internal static string FormatFailure(string details) => details.StartsWith("Отказ —", StringComparison.Ordinal)
        ? details
        : $"Отказ — {details}";

    private static string GetSummaryMessage(SteampowerCalculationWorkflowResult result, bool publish)
    {
        if (publish)
        {
            if (result.SaveNewArchive)
                return result.DateF is { } date
                    ? $"Успешно — расчёт сохранён. Дата записи: {date:dd.MM.yyyy HH:mm:ss}."
                    : "Успешно — расчёт сохранён.";
            return FormatFailure(result.ErrorMessage ?? "сохранение не подтверждено. Проверьте архив");
        }

        return result.ErrorMessage ?? (result switch
        {
            { Differences: > 0 } => "Сохранённый расчёт открыт. Обнаружены расхождения.",
            { Warnings: > 0 } => $"Сохранённый расчёт открыт. Предупреждений по данным точек: {result.Warnings}.",
            _ => "Сохранённый расчёт открыт. Расхождений нет."
        });
    }

    private async Task<bool> SaveInputAsync(int nodeId, DateTime date, double accounting, DataType data)
    {
        await _businessService.SaveInputAsync(nodeId, date, accounting, data);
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
        IReadOnlyList<string> stages,
        bool publish)
    {
        private int _currentStageIndex = 0;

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
                    ReportMessage(progress.Details);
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
            var stageName = StageName();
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
            var stageName = StageName();
            messenger.Send(new SteampowerWorkflowProgressMessage(
                stageName,
                _currentStageIndex,
                stages.Count,
                publish ? FormatFailure(details) : details,
                IsFailed: true));
        }

        private void ReportMessage(string message)
        {
            var stageName = StageName();
            messenger.Send(new SteampowerWorkflowProgressMessage(
                stageName,
                _currentStageIndex,
                stages.Count,
                message));
        }

        public void Stop(string message)
        {
            inner.Stop(message);
            ReportMessage(message);
        }

        private string StageName() => _currentStageIndex >= 0 && _currentStageIndex < stages.Count
            ? stages[_currentStageIndex]
            : string.Empty;
    }
}
