using System.Text.Json;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class UnifiedCalculationEngineTests
{
    [TestMethod]
    public void IncomingPowerAndBalanceAreSeparate()
    {
        var rows = UnifiedCalculationEngine.Calculate(new[] { Point(36, 100), Point(29, 60), Point(133, 708), Point(132, 1778.9) })
            .ToDictionary(n => n.Id);
        Assert.AreEqual(40d, rows[100017].BalP);
        Assert.AreEqual(100d, rows[100017].TotalValue);
        Assert.AreEqual(1244d, rows[100622].BalP);
        Assert.AreEqual(1244d, rows[200624].BalP);
        Assert.AreEqual(1344d, rows[300007].BalP);
        Assert.IsNull(rows[100022].BalP);
        Assert.IsNull(rows[300014].BalP);
        static MeasurementNodeDto Point(int id, double value) => new()
        {
            Id = id, Type = ObjectType.Point, DocId = DocumentType.Points, Accounting = value
        };
    }

    [TestMethod]
    public void NovemberDevelopmentReplay()
    {
        var path = Environment.GetEnvironmentVariable("EG_NOVEMBER_SNAPSHOT");
        if (string.IsNullOrEmpty(path)) Assert.Inconclusive("Требуется снимок Development за ноябрь 2026.");
        var input = JsonSerializer.Deserialize<List<MeasurementNodeDto>>(File.ReadAllText(path))!;
        var archived = input.Where(n => n.DocId == DocumentType.BalanceTotal).ToDictionary(n => n.Id, n => n.TotalValue);
        var current = UnifiedCalculationEngine.Calculate(input).ToDictionary(n => n.Id);
        CalculationEngine.ApplyDerivedValues(input);
        var old = input.ToDictionary(n => n.Id);
        Assert.HasCount(927, current);
        Assert.AreEqual(699, current.Values.Count(n => n.Type == ObjectType.Point && n.Ap.HasValue && n.BalP == null));
        Assert.AreEqual(408, input.Count(n => n.DocId == DocumentType.Points));
        Assert.AreEqual(918, current.Keys.Count(id => old.ContainsKey(id) && id < 300000));
        Assert.AreEqual(63643d, current[100017].BalP);
        Assert.AreEqual(4253d, current[100037].BalP);
        Assert.AreEqual(4918970d, current[300002].ApPPlus);
        Assert.AreEqual(19237d, current[300002].ApPMinus);
        var differences = new List<int>();
        foreach (var (id, target) in new Dictionary<int,int>
        {
            [300001]=300001, [300002]=300002, [300003]=300003, [300004]=300004, [300005]=100400,
            [300006]=100004, [300007]=300007, [300008]=100017, [300009]=100622,
            [300010]=100011, [300011]=100012, [300012]=100037, [300013]=100462
        })
        {
            var value = current[target].TotalValue;
            Console.WriteLine($"{id} -> {target}: archive={archived[id]}, old={old[id].TotalValue}, new={value}");
            if (value != old[id].TotalValue || value != archived[id]) differences.Add(id);
        }
        foreach (var row in current.Values.Where(n => old.ContainsKey(n.Id)))
        {
            var original = old[row.Id];
            if (row.DocId == DocumentType.BalanceTemplate &&
                (row.ApPPlus != original.ApPPlus || row.ApPMinus != original.ApPMinus))
                differences.Add(row.Id);
            if (row.DocId == DocumentType.SppTemplate && (row.Type == ObjectType.Point ? row.Ap : row.BalP) != original.ApP)
                differences.Add(row.Id);
        }
        Assert.IsEmpty(differences, string.Join(", ", differences));
    }
}
