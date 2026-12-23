using System.Globalization;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using Microsoft.VisualBasic.FileIO;

namespace EnergyGate.Core.BusinessLogic.Steampower;

public static class LegacyUnifiedCalculationEngine
{
    private static readonly Lazy<List<MeasurementNodeDto>> Template = new(ReadTemplate);

    private static List<MeasurementNodeDto> ReadTemplate()
    {
        using var stream = typeof(LegacyUnifiedCalculationEngine).Assembly.GetManifestResourceStream("Steampower.UnifiedTree.csv")!;
        using var parser = new TextFieldParser(stream);
        parser.SetDelimiters(";");
        parser.ReadFields();
        var nodes = new List<MeasurementNodeDto>();
        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields()!;
            string Field(int i) => fields[i] == @"\N" ? "" : fields[i];
            int Number(int i) => Field(i) == "" ? 0 : int.Parse(Field(i), CultureInfo.InvariantCulture);
            nodes.Add(new MeasurementNodeDto
            {
                Id = Number(0), Name = Field(1), Type = Enum.Parse<ObjectType>(Field(2), true),
                ParentId = Number(3), Sign = SteampowerWorkspaceMapper.ToDisplaySign(Field(4)),
                TypeId = Number(5), TypeIdT = Number(6), DocId = (DocumentType)Number(7),
                Koe = Field(8) == "" ? null : double.Parse(Field(8), CultureInfo.InvariantCulture),
                Tag = Field(9), Code1C = Field(11)
            });
        }
        return nodes;
    }

    public static IReadOnlyList<MeasurementNodeDto> Calculate(IEnumerable<MeasurementNodeDto> inputs)
    {
        var points = inputs.Where(node => node.Type == ObjectType.Point && node.DocId is DocumentType.Points or DocumentType.None)
            .ToDictionary(node => node.Id);
        var rows = Template.Value.Select(SteampowerWorkspaceMapper.CloneNode).ToList();
        var children = rows.ToLookup(node => node.ParentId);
        var result = new List<MeasurementNodeDto>();
        foreach (var root in children[0]) Visit(root, 0);
        return result;

        void Visit(MeasurementNodeDto node, int level)
        {
            node.Level = level;
            result.Add(node);
            if (node.Type == ObjectType.Point)
            {
                if (!points.TryGetValue(node.TypeId != 0 ? node.TypeId : node.TypeIdT, out var point)) return;
                node.Address = point.Address;
                node.Caption = point.Name;
                if (string.IsNullOrWhiteSpace(node.Name)) node.Name = point.Name;
                else node.ArchivePointName = point.Name;
                var coefficient = point.Coefficient.GetValueOrDefault() == 0 ? 1 : point.Coefficient.GetValueOrDefault();
                const int tsnHalf = 100622;
                var spp = node.DocId == DocumentType.SppTemplate || node.ParentId == tsnHalf;
                node.Coefficient = (spp ? 1 : coefficient) * (node.Koe ?? 1);
                if (point.Accounting is not double value) return;
                node.Ap = spp ? Round(value * coefficient) : value;
                var amount = Round(spp ? node.Ap.Value * (node.Koe ?? 1) : value * coefficient * (node.Koe ?? 1));
                if (node.Sign == "+") node.ApPPlus = amount;
                if (node.Sign == "-") node.ApPMinus = amount;
                return;
            }

            foreach (var child in children[node.Id].OrderBy(child => child.Type == ObjectType.Point))
            {
                Visit(child, level + 1);
                if (child.Sign == "__") continue;
                if (node.DocId == DocumentType.BalanceTemplate || child.Type == ObjectType.Point)
                {
                    if (child.ApPPlus is double plus) node.ApPPlus = (node.ApPPlus ?? 0) + plus;
                    if (child.ApPMinus is double minus) node.ApPMinus = (node.ApPMinus ?? 0) + minus;
                    continue;
                }

                if (child.TotalValue is not double amount) continue;
                var contribution = Round(amount * (child.Koe ?? 1));
                if (child.Sign == "+") node.ApPPlus = (node.ApPPlus ?? 0) + contribution;
                if (child.Sign == "-") node.ApPMinus = (node.ApPMinus ?? 0) + contribution;
            }
            if (node.ApPPlus.HasValue || node.ApPMinus.HasValue)
                node.BalP = (node.ApPPlus ?? 0) - (node.ApPMinus ?? 0);
            if (node.DocId == DocumentType.SppTemplate) node.BalP ??= 0;
            node.TotalValue = node.Tag switch
            {
                "ap+" => node.ApPPlus,
                "ap-" => node.ApPMinus,
                _ => node.BalP
            };
        }
    }

    private static double Round(double number) => Math.Round(number, MidpointRounding.AwayFromZero);
}
