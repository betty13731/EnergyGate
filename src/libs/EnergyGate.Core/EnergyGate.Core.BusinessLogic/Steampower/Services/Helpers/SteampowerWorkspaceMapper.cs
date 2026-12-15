using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerWorkspaceMapper
{
    public static MeasurementNodeDto CreateCurrentTreeNode(ArchiveTreeDataDto entity)
    {
        var node = CreateTreeNode(entity);
        node.Coefficient = 0;
        return node;
    }

    public static MeasurementNodeDto CreateArchivedTreeNode(ArchiveTreeDataDto entity)
    {
        var node = CreateTreeNode(entity);
        node.Data = ParseDataType(entity.Data);
        node.Auto = entity.Auto == true ? "r" : "w";
        node.Address = (entity.Addr ?? 0).ToString();
        node.ComPort = entity.ComPort ?? string.Empty;
        node.Ap = entity.Ap;
        node.ApP = entity.ApP;
        node.ApPPlus = entity.ApPPlus;
        node.ApPMinus = entity.ApPMinus;
        node.BalP = entity.BalP;
        node.Coefficient = entity.K;
        node.Klf = entity.Klf;
        node.Accounting = entity.Ap;
        node.TotalValue = entity.DocId == DocumentType.BalanceTotal ? entity.ApP : null;
        node.Ap1 = entity.Ap1;
        node.Ap2 = entity.Ap2;
        node.Ap3 = entity.Ap3;
        node.ApC = entity.ApC;
        node.Cnst = entity.Cnst;
        return node;
    }

    private static MeasurementNodeDto CreateTreeNode(ArchiveTreeDataDto entity) => new()
    {
        Id = entity.Id,
        ParentId = entity.Parent ?? 0,
        DocId = entity.DocId,
        Name = entity.Name,
        Type = entity.Type,
        Sign = ToDisplaySign(entity.Sign),
        TypeId = entity.TypeId ?? 0,
        TypeIdT = entity.TypeIdT ?? 0,
        Code1C = entity.Kod1C ?? string.Empty,
        Tag = entity.Tag ?? string.Empty,
        Koe = entity.Koe
    };

    public static MeasurementNodeDto CloneNode(MeasurementNodeDto node)
    {
        var clone = new MeasurementNodeDto
        {
            Id = node.Id,
            ParentId = node.ParentId,
            DocId = node.DocId,
            Level = node.Level,
            Name = node.Name,
            ArchivePointName = node.ArchivePointName,
            Caption = node.Caption,
            Type = node.Type,
            Address = node.Address,
            Sign = node.Sign,
            TypeId = node.TypeId,
            TypeIdT = node.TypeIdT,
            DevOrder = node.DevOrder,
            Code1C = node.Code1C,
            Data = node.Data,
            Auto = node.Auto,
            ComPort = node.ComPort,
            Tag = node.Tag,
            Koe = node.Koe,
            Ap = node.Ap,
            ApP = node.ApP,
            ApPPlus = node.ApPPlus,
            ApPMinus = node.ApPMinus,
            BalP = node.BalP,
            Klf = node.Klf,
            Ap1 = node.Ap1,
            Ap2 = node.Ap2,
            Ap3 = node.Ap3,
            ApC = node.ApC,
            Cnst = node.Cnst,
            Calculated = node.Calculated,
            ReportValue = node.ReportValue,
            SppDetailValue = node.SppDetailValue,
            SppTotalValue = node.SppTotalValue,
            TotalValue = node.TotalValue,
            Coefficient = node.Coefficient,
            Accounting = node.Accounting
        };
        foreach (var child in node.Children) clone.Children.Add(CloneNode(child));
        return clone;
    }

    public static int GetArchivePointId(MeasurementNodeDto node) => node.TypeIdT != 0 ? node.TypeIdT : node.TypeId;

    public static int GetCurrentPointId(MeasurementNodeDto node) => node.TypeId != 0 ? node.TypeId : node.TypeIdT;

    public static ArchiveTreeDataDto CreateArchiveTreeDataRow(MeasurementNodeDto node) => new()
    {
        Level = node.Level,
        Id = node.Id,
        Name = node.Name,
        Type = node.Type,
        Parent = node.ParentId == 0 ? null : node.ParentId,
        Sign = ToDatabaseSign(node.Sign),
        TypeId = node.TypeId == 0 ? null : node.TypeId,
        TypeIdT = node.TypeIdT == 0 ? null : node.TypeIdT,
        DocId = node.DocId,
        Koe = node.Koe,
        Tag = string.IsNullOrEmpty(node.Tag) ? null : node.Tag,
        ApC = node.Type == ObjectType.Point ? node.ApC ?? 0 : node.ApC,
        Fl = null,
        K = node.Coefficient,
        Addr = int.TryParse(node.Address, out var address) ? address : null,
        Ap = node.DocId is DocumentType.Points or DocumentType.None ? node.Accounting : node.Ap,
        Cnst = node.Cnst,
        Klf = node.Klf,
        Auto = node.Auto switch { "r" => true, "w" => false, _ => null },
        Data = node.Data switch { DataType.Power => "power", DataType.Energy => "energy", _ => null },
        Ap1 = node.Data == DataType.Power ? null : node.Ap1,
        Ap2 = node.Ap2,
        Ap3 = node.Ap3,
        ApPlus = node.ApPPlus,
        ApMinus = node.ApPMinus,
        Bal = node.BalP,
        ApP = node.DocId == DocumentType.BalanceTotal ? node.TotalValue : node.ApP,
        ApPPlus = node.ApPPlus,
        ApPMinus = node.ApPMinus,
        BalP = node.BalP,
        Chart = "N",
        ComPort = string.IsNullOrEmpty(node.ComPort) ? null : node.ComPort,
        Kod1C = string.IsNullOrEmpty(node.Code1C) ? null : node.Code1C
    };

    public static void AssignLevels(IReadOnlyList<MeasurementNodeDto> nodes)
    {
        var byId = nodes.ToDictionary(item => item.Id);
        var children = nodes.GroupBy(item => item.ParentId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var levels = new Dictionary<int, int>(nodes.Count);
        var pending = new Stack<MeasurementNodeDto>(nodes.Where(item => item.ParentId == 0));

        while (pending.TryPop(out var node))
        {
            if (levels.ContainsKey(node.Id)) continue;
            var level = node.ParentId == 0 || !levels.TryGetValue(node.ParentId, out var parentLevel)
                ? 0
                : parentLevel + 1;
            levels[node.Id] = node.Level = level;
            if (children.TryGetValue(node.Id, out var descendants))
                foreach (var child in descendants) pending.Push(child);
        }

        foreach (var node in nodes)
        {
            if (levels.ContainsKey(node.Id)) continue;

            var path = new List<MeasurementNodeDto>();
            var visited = new HashSet<int>();
            var current = node;
            while (!levels.ContainsKey(current.Id) && visited.Add(current.Id) && byId.TryGetValue(current.ParentId, out var parent))
            {
                path.Add(current);
                current = parent;
            }

            var level = levels.GetValueOrDefault(current.Id);
            for (var index = path.Count - 1; index >= 0; index--)
                levels[path[index].Id] = ++level;
            foreach (var item in path) item.Level = levels[item.Id];
        }
    }

    public static string? ToDatabaseSign(string? sign) => sign switch { "+" => "in", "-" => "out", "__" => "spr", "" => null, _ => sign };

    public static string ToDisplaySign(string? sign) => sign switch { "in" => "+", "out" => "-", "spr" => "__", _ => sign ?? string.Empty };

    public static DataType ParseDataType(string? value) => value?.ToLowerInvariant() switch
    {
        "power" => DataType.Power,
        "energy" => DataType.Energy,
        _ => DataType.None
    };
}
