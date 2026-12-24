using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using MeasurementNode = EnergyGate.Core.BusinessLogic.Contracts.MeasurementNodeDto;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerWorkspaceService(
    ISteampowerWorkspaceDataService workspaceDataService,
    IArchivedWorkspaceRecalculationService archivedWorkspaceRecalculationService) : ISteampowerWorkspaceService
{
    public Task<(IReadOnlyList<MeasurementNode> Workspace, IReadOnlyList<MeasurementNode> Templates)> LoadWorkspaceDataFromSnapshotAsync(
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default,
        bool applyConventionalCalculation = true)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!snapshot.MeasurementsLoaded)
            throw new InvalidOperationException("Входные показания расчётного запуска не загружены.");

        var period = snapshot.Period;
        var structureChoice = snapshot.StructureChoice;
        var templates = snapshot.Templates.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
        var points = snapshot.DevicePoints;
        List<MeasurementNode> workspace;

        if (structureChoice == CalculationStructureChoice.StoredArchive)
        {
            workspace = snapshot.ArchivedWorkspace.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
            workspaceDataService.ApplyCurrentPointNamesToArchivedTemplates(points, workspace);
        }
        else if (structureChoice == CalculationStructureChoice.ArchivedTree)
        {
            var calculated = archivedWorkspaceRecalculationService.Reconcile(snapshot).CalculatedWorkspace;
            workspace = calculated.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
        }
        else
        {
            workspace = (snapshot.CurrentWorkspace
                ?? throw new InvalidOperationException("Текущая структура расчётного запуска не загружена."))
                .Select(SteampowerWorkspaceMapper.CloneNode).ToList();
            workspaceDataService.LoadDeviceMetadata(points, workspace);
            workspaceDataService.LoadCurrentPointDataFromSnapshot(workspace, period, snapshot);
            if (applyConventionalCalculation)
                CalculationEngine.ApplyDerivedValues(workspace);
        }

        if (structureChoice != CalculationStructureChoice.CurrentTree)
        {
            workspaceDataService.LoadDeviceOrder(points, workspace);
            if (applyConventionalCalculation)
                CalculationEngine.PopulateSppReportValuesFromStoredValues(workspace);
        }

        return Task.FromResult<(IReadOnlyList<MeasurementNode>, IReadOnlyList<MeasurementNode>)>((workspace, templates));
    }
}
