using System.Data.Common;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerWorkspaceDataService(
    IVirtualPortService virtualPortService,
    IPointDataService pointDataService,
    IArchiveDataService archiveDataService) : ISteampowerWorkspaceDataService
{
    public async Task<SteampowerCalculationRunSnapshot> CreateCalculationRunSnapshotAsync(
        ReportPeriod period,
        CalculationStructureChoice structureChoice,
        CancellationToken cancellationToken = default)
    {
        var archiveFound = await archiveDataService.ArchiveExistsAsync(period.Choice, period.Date, cancellationToken);
        var snapshot = new SteampowerCalculationRunSnapshot(period, structureChoice, archiveFound);
        if (!archiveFound) return snapshot;

        snapshot.ArchivedWorkspace = await LoadArchivedTreeAsync(period, cancellationToken);
        snapshot.DevicePoints = await LoadDevicePointsAsync(cancellationToken);
        if (structureChoice == CalculationStructureChoice.CurrentTree)
        {
            snapshot.CurrentWorkspace = await LoadCurrentTreeAsync(cancellationToken);
            snapshot.Templates = ExtractTemplates(snapshot.CurrentWorkspace);
        }
        else
        {
            snapshot.Templates = await LoadCurrentTreeAsync(cancellationToken, templatesOnly: true);
        }

        await LoadCalculationRunMeasurementsAsync(snapshot, cancellationToken);
        return snapshot;
    }

    public async Task LoadCurrentCalculationRunDataAsync(
        SteampowerCalculationRunSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        if (snapshot.MeasurementsLoaded) return;

        snapshot.DevicePoints = await LoadDevicePointsAsync(cancellationToken);
        snapshot.CurrentWorkspace ??= await LoadCurrentTreeAsync(cancellationToken);
        snapshot.Templates = ExtractTemplates(snapshot.CurrentWorkspace);
        await LoadCalculationRunMeasurementsAsync(snapshot, cancellationToken);
    }

    private async Task LoadCalculationRunMeasurementsAsync(
        SteampowerCalculationRunSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var archivePoints = snapshot.ArchivedWorkspace
            .Where(IsMeasurementPoint)
            .ToList();
        var devicePoints = snapshot.DevicePoints
            .Where(device => device.Point.Data is DataType.Power or DataType.Energy)
            .ToList();
        var powerPointIds = archivePoints.Where(node => node.Data == DataType.Power).Select(node => node.Id)
            .Concat(devicePoints.Where(device => device.Point.Data == DataType.Power).Select(device => device.Point.Id))
            .Distinct().ToArray();
        var energyPointIds = archivePoints.Where(node => node.Data == DataType.Energy).Select(node => node.Id)
            .Concat(devicePoints.Where(device => device.Point.Data == DataType.Energy).Select(device => device.Point.Id))
            .Distinct().ToArray();
        var devicePointIds = devicePoints.Select(device => device.Point.Id).Distinct().ToArray();
        var readings = await pointDataService.LoadCalculationRunReadingsAsync(
            powerPointIds, energyPointIds, devicePointIds, snapshot.Period, cancellationToken);
        snapshot.Readings = readings;
        snapshot.MeasurementsLoaded = true;
    }

    private static bool IsMeasurementPoint(MeasurementNodeDto node) =>
        node.Type == ObjectType.Point
        && node.DocId is DocumentType.Points or DocumentType.None
        && node.Data is DataType.Power or DataType.Energy;

    private static List<MeasurementNodeDto> CloneNodes(IEnumerable<MeasurementNodeDto> nodes) =>
        nodes.Select(SteampowerWorkspaceMapper.CloneNode).ToList();

    private static List<MeasurementNodeDto> ExtractTemplates(IEnumerable<MeasurementNodeDto> nodes)
    {
        var templates = CloneNodes(nodes.Where(node => node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate));
        SteampowerWorkspaceMapper.AssignLevels(templates);
        return templates;
    }

    public async Task<IReadOnlyList<SteampowerDevicePoint>> LoadDevicePointsAsync(CancellationToken cancellationToken = default)
    {
        var ports = await virtualPortService.GetAllPorts(cancellationToken) ?? [];
        return ports
            .SelectMany(port => (port.AccPoints ?? []).Select(point => new SteampowerDevicePoint(
                point,
                port.Name ?? string.Empty,
                port.Order)))
            .ToList();
    }

    public async Task<List<MeasurementNodeDto>> LoadCurrentTreeAsync(
        CancellationToken cancellationToken,
        bool templatesOnly = false)
    {
        var rows = await archiveDataService.GetCurrentTreeAsync(templatesOnly, cancellationToken);
        var nodes = rows.Select(SteampowerWorkspaceMapper.CreateCurrentTreeNode).ToList();
        SteampowerWorkspaceMapper.AssignLevels(nodes);
        return nodes;
    }

    public async Task<List<MeasurementNodeDto>> LoadArchivedTreeAsync(ReportPeriod period, CancellationToken cancellationToken)
    {
        try
        {
            var rows = await archiveDataService.GetArchivedTreeAsync(period.Choice, period.Date, cancellationToken);
            var nodes = rows.Select(SteampowerWorkspaceMapper.CreateArchivedTreeNode).ToList();
            var pointNames = nodes
                .Where(node => node.Type == ObjectType.Point
                    && node.DocId is DocumentType.Points or DocumentType.None)
                .GroupBy(node => node.Id)
                .ToDictionary(
                    group => group.Key,
                    group => (group.FirstOrDefault(node => node.DocId == DocumentType.Points) ?? group.First()).Name);
            foreach (var node in nodes.Where(node => node.Type == ObjectType.Point
                && node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate))
            {
                var pointId = SteampowerWorkspaceMapper.GetArchivePointId(node);
                if (pointId != 0 && pointNames.TryGetValue(pointId, out var pointName))
                    node.ArchivePointName = pointName;
            }
            SteampowerWorkspaceMapper.AssignLevels(nodes);
            return nodes;
        }
        catch (DbException exception)
        {
            throw new InvalidOperationException("Не удалось загрузить архивное дерево Steampower из базы данных.", exception);
        }
    }

    public void LoadCurrentPointDataFromSnapshot(
        List<MeasurementNodeDto> nodes,
        ReportPeriod period,
        SteampowerCalculationRunSnapshot snapshot)
    {
        var pointIds = nodes.Where(IsMeasurementPoint).Select(node => node.Id).Distinct().ToArray();
        if (pointIds.Length == 0) return;
        var pointIdSet = pointIds.ToHashSet();
        var powerPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Power)
            .Select(node => node.Id).ToHashSet();
        var energyPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Energy)
            .Select(node => node.Id).ToHashSet();
        var (monthStart, lastDay, _) = SteampowerPeriodHelper.GetBounds(period);
        var powerRows = snapshot.Readings.PowerReadings.Where(item => powerPointIds.Contains(item.AccPointId)).ToList();
        var startRows = snapshot.Readings.EnergyStartBoundaryReadings
            .Where(item => energyPointIds.Contains(item.AccPointId)).ToList();
        startRows.AddRange(snapshot.Readings.PowerStartBoundaryReadings
            .Where(item => powerPointIds.Contains(item.AccPointId)));
        var endRows = snapshot.Readings.EndBoundaryReadings.Where(item => pointIdSet.Contains(item.AccPointId)).ToList();
        ApplyCurrentPointData(nodes, pointIdSet, lastDay, monthStart, powerRows, startRows, endRows);
    }

    private static void ApplyCurrentPointData(
        List<MeasurementNodeDto> nodes,
        HashSet<int> pointIdSet,
        DateTime lastDay,
        DateTime monthStart,
        IReadOnlyList<PowerReadingDto> powerRows,
        IReadOnlyList<EnergyReadingDto> startRows,
        IReadOnlyList<EnergyReadingDto> endRows)
    {
        var starts = startRows.ToDictionary(item => item.AccPointId, item => item.Ap);
        var ends = endRows.ToDictionary(item => item.AccPointId, item => item.Ap);
        var powerByDay = SteampowerPowerReadingsAggregator.AggregateHourlyAverageSum(powerRows);
        var powerByDevice = powerByDay.ToDictionary(device => device.Key, device => device.Value.Values.Sum());
        var days = (lastDay - monthStart).Days + 1;

        foreach (var node in nodes.Where(node => pointIdSet.Contains(node.Id)))
        {
            if (node.Data == DataType.Power)
            {
                powerByDevice.TryGetValue(node.Id, out var power);
                var hasPower = powerByDevice.ContainsKey(node.Id);
                var klf = node.Klf ?? 1;
                node.Ap1 = hasPower
                    ? Math.Round(power * klf, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap2 = starts.TryGetValue(node.Id, out var powerStart)
                    ? Math.Round(powerStart, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap3 = ends.TryGetValue(node.Id, out var powerEnd)
                    ? Math.Round(powerEnd, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.ApC = node.Cnst.GetValueOrDefault() == 0
                    ? null
                    : Math.Round(node.Cnst.Value * 24 * days, 0, MidpointRounding.AwayFromZero);
                node.Accounting = (node.Ap1 ?? 0) + (node.ApC ?? 0);
            }
            else
            {
                node.Ap1 = starts.TryGetValue(node.Id, out var start)
                    ? Math.Round(start, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap2 = ends.TryGetValue(node.Id, out var end)
                    ? Math.Round(end, 1, MidpointRounding.AwayFromZero)
                    : null;
                node.Ap3 = null;
                node.ApC = null;
                node.Cnst = null;
                node.Accounting = node.Ap1.HasValue && node.Ap2.HasValue
                    ? (node.Ap2.Value - node.Ap1.Value) * node.Klf.GetValueOrDefault(1)
                    : 0;
            }
            node.Calculated = node.Accounting.HasValue && node.Coefficient.HasValue
                ? node.Accounting.Value * node.Coefficient.Value
                : null;
        }
    }

    public void LoadDeviceMetadata(IEnumerable<SteampowerDevicePoint> points, List<MeasurementNodeDto> nodes)
    {
        var devicesById = points.ToDictionary(device => device.Point.Id);
        var byId = nodes.ToDictionary(node => node.Id);

        foreach (var device in points)
        {
            var point = device.Point;
            if (!byId.TryGetValue(point.Id, out var node))
            {
                node = new MeasurementNodeDto { Id = point.Id, ParentId = 0, DocId = DocumentType.Points, Type = ObjectType.Point };
                nodes.Add(node);
                byId[point.Id] = node;
            }
            ApplyDeviceMetadata(node, device, includeAccounting: true);
        }

        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point && (node.DocId == DocumentType.BalanceTemplate || node.DocId == DocumentType.SppTemplate) && (node.TypeId != 0 || node.TypeIdT != 0)))
        {
            if (!devicesById.TryGetValue(SteampowerWorkspaceMapper.GetCurrentPointId(node), out var device)) continue;
            ApplyDeviceMetadata(node, device, includeAccounting: false);
        }
    }

    public void ApplyCurrentDeviceMetadataToArchivedNodes(
        IEnumerable<SteampowerDevicePoint> points,
        IEnumerable<MeasurementNodeDto> nodes)
    {
        var devicesById = points.ToDictionary(item => item.Point.Id);
        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point))
        {
            var pointId = node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate
                ? SteampowerWorkspaceMapper.GetArchivePointId(node)
                : node.Id;
            if (devicesById.TryGetValue(pointId, out var device))
                ApplyDeviceMetadata(node, device, includeAccounting: node.DocId is DocumentType.Points or DocumentType.None);
        }
    }

    public void ApplyCurrentPointNamesToArchivedTemplates(
        IEnumerable<SteampowerDevicePoint> points,
        IEnumerable<MeasurementNodeDto> nodes)
    {
        var namesById = points.ToDictionary(item => item.Point.Id, item => item.Point.Name ?? string.Empty);
        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point
            && node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate))
        {
            var pointId = SteampowerWorkspaceMapper.GetArchivePointId(node);
            if (namesById.TryGetValue(pointId, out var pointName))
                node.Caption = pointName;
        }
    }

    public void LoadDeviceOrder(
        IEnumerable<SteampowerDevicePoint> points,
        IEnumerable<MeasurementNodeDto> nodes)
    {
        var orders = points.ToDictionary(
            device => device.Point.Id,
            GetDeviceOrder);

        foreach (var node in nodes.Where(node => node.Type == ObjectType.Point))
        {
            var deviceId = node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate
                ? SteampowerWorkspaceMapper.GetCurrentPointId(node)
                : node.Id;
            if (orders.TryGetValue(deviceId, out var order)) node.DevOrder = order;
        }
    }

    public void ResetDerivedValues(IEnumerable<MeasurementNodeDto> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.DocId is DocumentType.Points or DocumentType.None && node.Type == ObjectType.Point)
                continue;

            node.Ap = null;
            node.ApP = null;
            node.ApPPlus = null;
            node.ApPMinus = null;
            node.BalP = null;
            node.Calculated = null;
            node.ReportValue = null;
            node.SppDetailValue = null;
            node.SppTotalValue = null;
            node.TotalValue = null;
            node.Accounting = null;
        }
    }

    public string GetComPort(SteampowerDevicePoint device) =>
        string.IsNullOrWhiteSpace(device.PortName)
            ? device.Point.VirtualPortId.ToString()
            : device.PortName;

    private void ApplyDeviceMetadata(MeasurementNodeDto node, SteampowerDevicePoint device, bool includeAccounting)
    {
        var point = device.Point;
        node.Caption = point.Name ?? string.Empty;
        node.Address = point.Addr.ToString();
        node.Data = point.Data;
        node.Auto = point.Auto ? "r" : "w";
        node.ComPort = GetComPort(device);
        node.DevOrder = GetDeviceOrder(device);
        node.Klf = point.Klf;
        node.Cnst = point.Cnst;
        if (!includeAccounting) return;

        node.Name = point.Name ?? string.Empty;
        node.ApC = point.Cnst;
        node.Coefficient = (double?)point.K ?? 0;
    }

    private static int GetDeviceOrder(SteampowerDevicePoint device) =>
        device.PortOrder * 10000 + (int)(device.Point.Order ?? 0);

}
