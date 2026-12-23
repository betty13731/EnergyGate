using System.Text.Json;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class UnifiedCalculationEngineTests
{
    [TestMethod]
    public void Calculate_UsesAllTemplateRowsAndResolvesPointSources()
    {
        var inputs = new[]
        {
            Point(36, 100),
            Point(29, 60),
            new MeasurementNodeDto { Id = 37, Type = ObjectType.Point, DocId = DocumentType.None, Accounting = 50 },
            new MeasurementNodeDto
            {
                Id = 300001, Name = "Дебаланс (Потери)", Type = ObjectType.Object,
                DocId = DocumentType.BalanceTotal, Tag = "bal"
            },
            new MeasurementNodeDto
            {
                Id = 100001, ParentId = 300001, Name = "Потребители", Type = ObjectType.Group,
                DocId = DocumentType.BalanceTemplate, Sign = "+", Tag = "bal"
            },
            new MeasurementNodeDto
            {
                Id = 100002, ParentId = 100001, Name = "Приход", Type = ObjectType.Point,
                DocId = DocumentType.BalanceTemplate, TypeId = 36, Sign = "+"
            },
            new MeasurementNodeDto
            {
                Id = 100003, ParentId = 100001, Name = "Расход", Type = ObjectType.Point,
                DocId = DocumentType.BalanceTemplate, TypeId = 29, Sign = "-"
            },
            new MeasurementNodeDto
            {
                Id = 200001, ParentId = 300001, Name = "СПП", Type = ObjectType.Group,
                DocId = DocumentType.SppTemplate, Sign = "-"
            },
            new MeasurementNodeDto
            {
                Id = 200002, ParentId = 200001, Name = "Тепло", Type = ObjectType.Point,
                DocId = DocumentType.SppTemplate, TypeId = 36, Sign = "+"
            }
        };

        var unifiedInput = UnifiedCalculationWorkspace.FromWorkspace(inputs);
        var rows = UnifiedCalculationEngine.Calculate(unifiedInput).ToDictionary(node => node.Id);

        Assert.HasCount(6, unifiedInput.TreeNodes);
        Assert.HasCount(3, unifiedInput.Points);
        Assert.HasCount(6, rows);
        Assert.AreEqual(100d, rows[100001].ApPPlus);
        Assert.AreEqual(60d, rows[100001].ApPMinus);
        Assert.AreEqual(40d, rows[100001].TotalValue);
        Assert.AreEqual(100d, rows[200001].TotalValue);
        Assert.AreEqual(-60d, rows[300001].TotalValue);
        Assert.IsFalse(rows.ContainsKey(36));
        static MeasurementNodeDto Point(int id, double value) => new()
        {
            Id = id, Type = ObjectType.Point, DocId = DocumentType.Points, Accounting = value
        };
    }

    [TestMethod]
    public void Calculate_ReturnsNoUnifiedRowsWithoutDebalanceObjectRoot()
    {
        var nodes = new[]
        {
            new MeasurementNodeDto
            {
                Id = 300001, Name = "Обычный баланс", Type = ObjectType.Object,
                DocId = DocumentType.BalanceTotal
            }
        };

        Assert.IsEmpty(UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromWorkspace(nodes)));
    }

    [TestMethod]
    public void NovemberDevelopmentReplay_ReportsUnifiedAndStandardBalanceDifferences()
    {
        var path = Environment.GetEnvironmentVariable("EG_NOVEMBER_SNAPSHOT");
        if (string.IsNullOrEmpty(path)) Assert.Inconclusive("Требуется снимок Development за ноябрь 2026.");
        var input = JsonSerializer.Deserialize<List<MeasurementNodeDto>>(File.ReadAllText(path))!;
        var templateCount = input.Count(node => node.DocId is DocumentType.BalanceTemplate
            or DocumentType.SppTemplate or DocumentType.BalanceTotal);
        var unified = UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromWorkspace(input))
            .ToDictionary(node => node.Id);
        CalculationEngine.ApplyDerivedValues(input);
        var standard = input.Where(node => node.DocId == DocumentType.BalanceTotal)
            .ToDictionary(node => node.Id);
        var unifiedTotals = unified.Values.Where(node => node.DocId == DocumentType.BalanceTotal)
            .ToDictionary(node => node.Id);
        var differences = unifiedTotals.Keys
            .Where(id => !standard.TryGetValue(id, out var node) || unifiedTotals[id].TotalValue != node.TotalValue)
            .ToArray();

        Console.WriteLine($"Template rows: unified={unified.Count}, workspace={templateCount}; BalanceTotal rows: unified={unifiedTotals.Count}, standard={standard.Count}, differences={differences.Length}");
        foreach (var id in differences)
            Console.WriteLine($"{id}: unified={unifiedTotals[id].TotalValue}, standard={standard.GetValueOrDefault(id)?.TotalValue}");

        Assert.AreEqual(templateCount, unified.Count);
        Assert.AreEqual(standard.Count, unifiedTotals.Count);
        Assert.IsTrue(unifiedTotals.Keys.All(standard.ContainsKey));
    }
}
