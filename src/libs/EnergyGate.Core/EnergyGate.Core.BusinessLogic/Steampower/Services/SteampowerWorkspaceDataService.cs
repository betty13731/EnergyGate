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

    public async Task<(bool Archived, List<MeasurementNodeDto> Nodes)> LoadWorkspaceTreeAsync(
        ReportPeriod period,
        CancellationToken cancellationToken,
        bool forceCurrentTree = false)
    {
        var archived = !forceCurrentTree
            && await archiveDataService.ArchiveExistsAsync(period.Choice, period.Date, cancellationToken);
        var nodes = archived
            ? await LoadArchivedTreeAsync(period, cancellationToken)
            : await LoadCurrentTreeAsync(cancellationToken);
        return (archived, nodes);
    }

    public async Task<List<MeasurementNodeDto>> LoadCurrentTreeAsync(
        CancellationToken cancellationToken,
        bool templatesOnly = false)
    {
        var rows = await archiveDataService.GetCurrentTreeAsync(templatesOnly, cancellationToken);
        var nodes = rows.Select(entity => new MeasurementNodeDto
            {
                Id = entity.Id,
                ParentId = entity.Parent ?? 0,
                DocId = entity.DocId,
                Name = entity.Name,
                Type = entity.Type,
                Sign = SteampowerWorkspaceMapper.ToDisplaySign(entity.Sign),
                TypeId = entity.TypeId ?? 0,
                TypeIdT = entity.TypeIdT ?? 0,
                Code1C = entity.Kod1C ?? string.Empty,
                Tag = entity.Tag ?? string.Empty,
                Koe = entity.Koe,
                Coefficient = 0
            })
            .ToList();
        SteampowerWorkspaceMapper.AssignLevels(nodes);
        return nodes;
    }

    public async Task<List<MeasurementNodeDto>> LoadArchivedTreeAsync(ReportPeriod period, CancellationToken cancellationToken)
    {
        try
        {
            var rows = await archiveDataService.GetArchivedTreeAsync(period.Choice, period.Date, cancellationToken);
            var nodes = rows.Select(entity => new MeasurementNodeDto
                {
                    Id = entity.Id,
                    ParentId = entity.Parent ?? 0,
                    DocId = entity.DocId,
                    Name = entity.Name,
                    Type = entity.Type,
                    Sign = SteampowerWorkspaceMapper.ToDisplaySign(entity.Sign),
                    TypeId = entity.TypeId ?? 0,
                    TypeIdT = entity.TypeIdT ?? 0,
                    Code1C = entity.Kod1C ?? string.Empty,
                    Data = SteampowerWorkspaceMapper.ParseDataType(entity.Data),
                    Auto = entity.Auto == true ? "r" : "w",
                    Address = (entity.Addr ?? 0).ToString(),
                    ComPort = entity.ComPort ?? string.Empty,
                    Tag = entity.Tag ?? string.Empty,
                    Koe = entity.Koe,
                    Ap = entity.Ap,
                    ApP = entity.ApP,
                    ApPPlus = entity.ApPPlus,
                    ApPMinus = entity.ApPMinus,
                    BalP = entity.BalP,
                    Coefficient = entity.K,
                    Klf = entity.Klf,
                    Accounting = entity.Ap,
                    TotalValue = entity.DocId == DocumentType.BalanceTotal ? entity.ApP : null,
                    Ap1 = entity.Ap1,
                    Ap2 = entity.Ap2,
                    Ap3 = entity.Ap3,
                    ApC = entity.ApC,
                    Cnst = entity.Cnst
                })
                .ToList();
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

    public async Task LoadCurrentPointDataAsync(
        List<MeasurementNodeDto> nodes,
        ReportPeriod period,
        CancellationToken cancellationToken)
    {
        var (monthStart, lastDay, endExclusive) = SteampowerPeriodHelper.GetBounds(period);
        var pointIds = nodes
            .Where(node => node.Type == ObjectType.Point
                && (node.DocId == DocumentType.Points || node.DocId == DocumentType.None)
                && (node.Data == DataType.Power || node.Data == DataType.Energy))
            .Select(node => node.Id)
            .Distinct()
            .ToArray();
        if (pointIds.Length == 0) return;
        var pointIdSet = pointIds.ToHashSet();

        var powerPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Power)
            .Select(node => node.Id).ToArray();
        var energyPointIds = nodes.Where(node => pointIdSet.Contains(node.Id) && node.Data == DataType.Energy)
            .Select(node => node.Id).ToArray();
        var powerRows = await pointDataService.GetPowerReadingsAsync(
            powerPointIds, monthStart, endExclusive, cancellationToken);
        var startRows = (await pointDataService.GetLatestEnergyReadingsInRangeAsync(
            energyPointIds, monthStart.AddMinutes(-30), monthStart, cancellationToken)).ToList();
        startRows.AddRange(await pointDataService.GetLatestEnergyReadingsInRangeAsync(
            powerPointIds, monthStart.AddMinutes(-45), monthStart, cancellationToken));
        var endRows = await pointDataService.GetLatestEnergyReadingsInRangeAsync(
            pointIds, lastDay, endExclusive, cancellationToken);
        var starts = startRows.ToDictionary(item => item.AccPointId, item => item.Ap);
        var ends = endRows.ToDictionary(item => item.AccPointId, item => item.Ap);
        var powerByDay = SteampowerPowerReadingsAggregator.AggregateByDeviceAndDay(
            powerRows,
            day => day.GroupBy(item => item.Date.Hour)
                .Sum(hour => hour.Average(item => (decimal)item.Ap)));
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
                    ? (double)Math.Round(power * (decimal)klf, 1, MidpointRounding.AwayFromZero)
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