using System.Data.Common;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerWorkspaceDataService(
    IVirtualPortService virtualPortService,
    IPointDataService pointDataService,
    IArchiveDataService archiveDataService,
    IDbContextFactory<DevicesContext>? devicesContextFactory = null,
    IMapper? mapper = null) : ISteampowerWorkspaceDataService
{
    public async Task<InputWorkspace> LoadInputWorkspaceAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        if (devicesContextFactory is null || mapper is null)
            throw new InvalidOperationException("Источник приборов не настроен.");

        await using var db = await devicesContextFactory.CreateDbContextAsync(cancellationToken);
        var entities = await db.AccPoints.AsNoTracking()
            .Where(point => !point.Auto)
            .ToListAsync(cancellationToken);
        var ports = (await LoadDevicePointsAsync(cancellationToken)).ToDictionary(d => d.Point.Id);
        var devices = mapper.Map<List<AccPointDto>>(entities)
            .Where(point => point.Data is DataType.Power or DataType.Energy)
            .Select(point => ports.TryGetValue(point.Id, out var port)
                ? new SteampowerDevicePoint(point, port.PortName, port.PortOrder)
                : new SteampowerDevicePoint(point, string.Empty, 0)).ToList();
        var nodes = devices.Select(device =>
        {
            var node = new MeasurementNodeDto { Id = device.Point.Id, DocId = DocumentType.Points, Type = ObjectType.Point };
            ApplyDeviceMetadata(node, device, includeAccounting: true);
            return node;
        }).ToList();

        var readings = await pointDataService.LoadCalculationRunReadingsAsync(
            devices.Where(d => d.Point.Data == DataType.Power).Select(d => d.Point.Id).ToArray(),
            devices.Where(d => d.Point.Data == DataType.Energy).Select(d => d.Point.Id).ToArray(),
            [], period, cancellationToken);
        var (monthStart, lastDay, _) = PeriodHelper.GetBounds(period);
        var starts = readings.EnergyStartBoundaryReadings.Concat(readings.PowerStartBoundaryReadings).ToList();
        ApplyCurrentPointData(nodes, nodes.Select(n => n.Id).ToHashSet(), lastDay, monthStart,
            readings.PowerReadings, starts, readings.EndBoundaryReadings);

        var energyStarts = readings.EnergyStartBoundaryReadings.ToDictionary(r => r.AccPointId, r => r.Ap);
        var energyEnds = readings.EndBoundaryReadings.ToDictionary(r => r.AccPointId, r => r.Ap);
        foreach (var node in nodes.Where(n => n.Data == DataType.Energy))
        {
            node.Ap1 = energyStarts.TryGetValue(node.Id, out var start) ? start : null;
            node.Ap2 = energyEnds.TryGetValue(node.Id, out var end) ? end : null;
        }

        var archiveFound = await archiveDataService.ArchiveExistsAsync(period.Choice, period.Date, cancellationToken);
        var archived = archiveFound ? await LoadArchivedTreeAsync(period, cancellationToken) : [];
        var ids = nodes.Select(n => n.Id).ToHashSet();
        var archivedPoints = archived.Where(n => IsMeasurementPoint(n) && ids.Contains(n.Id)).ToList();
        var comparison = new ArchiveComparisonService(this);
        var values = archivedPoints.ToDictionary(n => n.Id, comparison.CaptureAuditValues);
        var rows = comparison.CompareRecalculatedArchive(nodes, values).Rows;
        var archivedIds = archivedPoints.Select(n => n.Id).ToHashSet();
        var states = comparison.CompareArchivedPointState(archivedPoints,
            devices.Where(d => archivedIds.Contains(d.Point.Id))).ToList();
        foreach (var device in devices.Where(d => !archivedIds.Contains(d.Point.Id)))
            states.Add(new(device.Point.Id, device.Point.Name ?? string.Empty, "Архив", "нет в архиве", "есть сейчас", true));
        var powerDate = period.GetInputDates().Power;
        var powerInputs = readings.PowerReadings.Where(r => r.Date == powerDate)
            .ToDictionary(r => r.AccPointId, r => r.Ap);
        foreach (var node in nodes.Where(n => n.Data == DataType.Power))
            node.Accounting = powerInputs.TryGetValue(node.Id, out var value) ? value : null;

        return new InputWorkspace(nodes, new CalculationAuditReport(period.Date, period.Choice.ToString(),
            archiveFound, [], rows, PointStateChanges: states));
    }

    public async Task<CalculationSnapshot> CreateCalculationRunSnapshotAsync(
        ReportPeriod period,
        CalculationStructureChoice structureChoice,
        CancellationToken cancellationToken = default)
    {
        var header = await archiveDataService.GetArchiveHeaderAsync(period.Choice, period.Date, cancellationToken);
        if (header?.IsFrozen == true && structureChoice != CalculationStructureChoice.StoredArchive)
            throw new ArchiveFrozenException();
        var snapshot = new CalculationSnapshot(period, structureChoice, header.HasValue)
        {
            IsFrozen = header?.IsFrozen == true,
            DateF = header?.DateF
        };
        if (!header.HasValue) return snapshot;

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
        CalculationSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        if (snapshot.MeasurementsLoaded) return;

        snapshot.DevicePoints = await LoadDevicePointsAsync(cancellationToken);
        snapshot.CurrentWorkspace ??= await LoadCurrentTreeAsync(cancellationToken);
        snapshot.Templates = ExtractTemplates(snapshot.CurrentWorkspace);
        await LoadCalculationRunMeasurementsAsync(snapshot, cancellationToken);
    }

    private async Task LoadCalculationRunMeasurementsAsync(
        CalculationSnapshot snapshot,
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
            powerPointIds, energyPointIds, devicePointIds, snapshot.Period, cancellationToken, refresh: true);
        snapshot.Readings = readings;
        snapshot.MeasurementsLoaded = true;
    }

    private static bool IsMeasurementPoint(MeasurementNodeDto node) =>
        node.Type == ObjectType.Point
        && node.DocId is DocumentType.Points or DocumentType.None
        && node.Data is DataType.Power or DataType.Energy;

    private static List<MeasurementNodeDto> ExtractTemplates(IEnumerable<MeasurementNodeDto> nodes)
    {
        var templates = nodes.Where(node => node.DocId is DocumentType.BalanceTemplate or DocumentType.SppTemplate or DocumentType.BalanceTotal)
            .Select(SteampowerWorkspaceMapper.CloneNode).ToList();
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
        CalculationSnapshot snapshot)
    {
        var pointIds = nodes.Where(IsMeasurementPoint).Select(node => node.Id).Distinct().ToArray();
        if (pointIds.Length == 0) return;
        var pointIdSet = pointIds.ToHashSet();
        var powerPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Power)
            .Select(node => node.Id).ToHashSet();
        var energyPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Energy)
            .Select(node => node.Id).ToHashSet();
        var (monthStart, lastDay, _) = PeriodHelper.GetBounds(period);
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
        var powerByDay = PowerReadingsAggregator.AggregateHourlyAverageSum(powerRows);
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
