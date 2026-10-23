using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Services;

/// <summary>
/// Координатор расчёта и загрузки данных периода Steampower.
/// Регистрируется в шине сообщений и обрабатывает SteampowerLoadPeriodRequest,
/// публикуя прогресс в виде SteampowerWorkflowProgressMessage.
/// Не объявляется sealed согласно регламенту проекта.
/// </summary>
public class SteampowerWorkflowCoordinator
{
    private readonly ISteampowerClientService _businessService;
    private readonly ICalculationWorkflowDialogService _workflowDialogService;
    private readonly IMessenger _messenger;
    private readonly SteampowerCalculationWorkflowRunner _workflowRunner;

    public SteampowerWorkflowCoordinator(
        ISteampowerClientService businessService,
        ICalculationWorkflowDialogService workflowDialogService,
        IMessenger messenger)
    {
        _businessService = businessService;
        _workflowDialogService = workflowDialogService;
        _messenger = messenger;
        _workflowRunner = new SteampowerCalculationWorkflowRunner(businessService);

        _messenger.Register<SteampowerLoadPeriodRequest>(this, (_, request) =>
            request.Reply(ExecutePeriodLoadAsync(request.Period, request.ForceReload)));

        _messenger.Register<CheckDatabaseAvailabilityRequest>(this, (_, request) =>
            request.Reply(_businessService.CheckDatabaseAvailabilityAsync()));

        _messenger.Register<SteampowerAuditPointStateRequest>(this, (_, request) =>
            request.Reply(_businessService.AuditArchivePointStateAsync(request.Period)));

        _messenger.Register<SteampowerSaveNodeRequest>(this, (_, request) =>
            request.Reply(SaveNodeAsync(request.Node, request.Period)));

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

    public async Task<SteampowerLoadPeriodResult?> ExecutePeriodLoadAsync(ReportPeriod period, bool forceReload)
    {
        SteampowerCalculationWorkflowResult? workflowResult = null;
        var hasArchive = false;

        await _workflowDialogService.RunAsync(
            $"Формирование расчёта: {period.Label} {period.Date:yyyy-MM-dd}",
            _workflowRunner.Stages,
            async session =>
            {
                var progressSession = new ReportingWorkflowSession(session, _messenger, _workflowRunner.Stages);
                try
                {
                    workflowResult = await _workflowRunner.RunAsync(
                        period,
                        forceReload,
                        progressSession,
                        message => progressSession.ReportMessage(message),
                        archiveAvailable => hasArchive = archiveAvailable);

                    if (workflowResult is null)
                        return;

                    progressSession.CompleteStage($"Получено узлов: {workflowResult.Workspace.Count}; дневных измерений: {workflowResult.DailyMeasurements.Count}.");
                    progressSession.StartStage(_workflowRunner.Stages[6]);
                    progressSession.CompleteStage($"Данные загружены, шаблонов: {workflowResult.Templates.Count}.");

                    progressSession.StartStage(_workflowRunner.Stages[7]);
                    var summary = workflowResult.SaveNewArchive
                        ? "Расчёт сформирован, сохранён в архив и открыт на вкладке расчёта подстанции."
                        : workflowResult.RecalculateArchived
                            ? "Расчёт переформирован по структуре архива и открыт на вкладке расчёта подстанции."
                            : workflowResult.Warnings > 0
                                ? $"Архивный расчёт открыт без пересчёта; предупреждений по данным точек: {workflowResult.Warnings}."
                                : "Архивный расчёт совпадает с текущими данными и открыт без пересчёта.";
                    progressSession.CompleteStage(summary);
                    progressSession.Complete(summary);
                }
                catch (Exception exception)
                {
                    progressSession.FailStage(exception.Message);
                    throw;
                }
            });

        if (workflowResult is null)
            return null;

        var summaryMessage = workflowResult.SaveNewArchive
            ? "Расчёт сформирован, сохранён в архив и открыт на вкладке расчёта подстанции."
            : workflowResult.RecalculateArchived
                ? "Расчёт переформирован по структуре архива и открыт на вкладке расчёта подстанции."
                : workflowResult.Warnings > 0
                    ? $"Архивный расчёт открыт без пересчёта; предупреждений по данным точек: {workflowResult.Warnings}."
                    : "Архивный расчёт совпадает с текущими данными и открыт без пересчёта.";

        return new SteampowerLoadPeriodResult
        {
            Period = period,
            RawWorkspace = workflowResult.Workspace,
            Templates = workflowResult.Templates,
            DailyMeasurements = workflowResult.DailyMeasurements,
            HasArchive = hasArchive,
            RecalculateArchived = workflowResult.RecalculateArchived,
            SaveNewArchive = workflowResult.SaveNewArchive,
            HasDifferences = workflowResult.HasDifferences,
            Differences = workflowResult.Differences,
            PointChanges = workflowResult.PointChanges,
            Warnings = workflowResult.Warnings,
            DeletedArchiveRows = workflowResult.DeletedArchiveRows,
            PeriodCacheCleared = workflowResult.PeriodCacheCleared,
            SummaryMessage = summaryMessage
        };
    }

    private async Task<bool> SaveNodeAsync(NodeModel node, ReportPeriod period)
    {
        await _businessService.SaveNodeAsync(node, period);
        return true;
    }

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
        IReadOnlyList<string> stages) : ICalculationWorkflowSession
    {
        private int _currentStageIndex = 0;

        public bool DeleteArchiveAndCache => inner.DeleteArchiveAndCache;

        public void StartStage(string name)
        {
            var index = -1;
            for (var i = 0; i < stages.Count; i++)
            {
                if (string.Equals(stages[i], name, StringComparison.Ordinal))
                {
                    index = i;
                    break;
                }
            }
            _currentStageIndex = index >= 0 ? index : 0;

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

        public void FailStage(string details)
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

        public void AddMessage(string message)
        {
            inner.AddMessage(message);
            ReportMessage(message);
        }

        public void ReportMessage(string message)
        {
            var stageName = _currentStageIndex < stages.Count ? stages[_currentStageIndex] : string.Empty;
            messenger.Send(new SteampowerWorkflowProgressMessage(
                stageName,
                _currentStageIndex,
                stages.Count,
                message));
        }

        public Task<bool> ConfirmAsync(string title, string message) =>
            inner.ConfirmAsync(title, message);

        public void Stop(string message) => inner.Stop(message);

        public void Complete(string message) => inner.Complete(message);
    }
}
