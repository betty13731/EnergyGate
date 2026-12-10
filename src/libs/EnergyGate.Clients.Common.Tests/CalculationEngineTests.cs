using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class CalculationEngineTests
{
    [TestMethod]
    public void ApplyDerivedValues_BalanceTemplateAggregatesFlatTreeAndExcludesHiddenChildren()
    {
        var plusSource = Source(1, 10, 1);
        var minusSource = Source(2, 4, 1);
        var hiddenSource = Source(3, 100, 1);
        var root = new MeasurementNodeDto { Id = 100, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Object };
        var group = new MeasurementNodeDto { Id = 101, ParentId = root.Id, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Group };
        var plusPoint = BalancePoint(102, group.Id, plusSource.Id, "+");
        var minusPoint = BalancePoint(103, group.Id, minusSource.Id, "-");
        var hiddenPoint = BalancePoint(104, group.Id, hiddenSource.Id, "__");
        var nodes = new[] { plusSource, minusSource, hiddenSource, root, group, plusPoint, minusPoint, hiddenPoint };

        CalculationEngine.ApplyDerivedValues(nodes);

        Assert.AreEqual(10d, group.ApPPlus);
        Assert.AreEqual(4d, group.ApPMinus);
        Assert.AreEqual(6d, group.BalP);
        Assert.AreEqual(group.ApPPlus, root.ApPPlus);
        Assert.AreEqual(group.ApPMinus, root.ApPMinus);
        Assert.AreEqual(6d, root.BalP);
    }

    [TestMethod]
    public void ApplyDerivedValues_BalancePointAppliesCoefficientsAndRoundsMidpointsAwayFromZero()
    {
        var scaledSource = Source(1, 1.5, 2);
        var zeroCoefficientSource = Source(2, 1.5, 0);
        var scaledPoint = BalancePoint(101, 0, scaledSource.Id, "+", 0.5);
        var zeroCoefficientPoint = BalancePoint(102, 0, zeroCoefficientSource.Id, "+");

        CalculationEngine.ApplyDerivedValues([scaledSource, zeroCoefficientSource, scaledPoint, zeroCoefficientPoint]);

        Assert.AreEqual(2d, scaledPoint.ApPPlus);
        Assert.AreEqual(3d, scaledPoint.ApP);
        Assert.AreEqual(2d, scaledPoint.Coefficient);
        Assert.AreEqual(2d, zeroCoefficientPoint.ApPPlus);
        Assert.AreEqual(2d, zeroCoefficientPoint.ApP);
    }

    [TestMethod]
    public void ApplyDerivedValues_SppTemplateAggregatesSignedAndScaledPoints()
    {
        var plusSource = Source(1, 1.5, 1);
        var minusSource = Source(2, 1.5, 1);
        var root = new MeasurementNodeDto { Id = 200, DocId = DocumentType.SppTemplate, Type = ObjectType.Group };
        var plusPoint = SppPoint(201, root.Id, plusSource.Id, "+", 2);
        var minusPoint = SppPoint(202, root.Id, minusSource.Id, "-");

        CalculationEngine.ApplyDerivedValues([plusSource, minusSource, root, plusPoint, minusPoint]);

        Assert.AreEqual(2d, plusPoint.ApP);
        Assert.AreEqual(2d, minusPoint.ApP);
        Assert.AreEqual(2d, root.ApP);
        Assert.AreEqual(2d, root.ReportValue);
    }

    private static MeasurementNodeDto Source(int id, double accounting, double coefficient) => new()
    {
        Id = id,
        DocId = DocumentType.Points,
        Type = ObjectType.Point,
        Accounting = accounting,
        Coefficient = coefficient
    };

    private static MeasurementNodeDto BalancePoint(int id, int parentId, int sourceId, string sign, double? coefficient = null) => new()
    {
        Id = id,
        ParentId = parentId,
        DocId = DocumentType.BalanceTemplate,
        Type = ObjectType.Point,
        TypeId = sourceId,
        Sign = sign,
        Koe = coefficient
    };

    private static MeasurementNodeDto SppPoint(int id, int parentId, int sourceId, string sign, double? coefficient = null) => new()
    {
        Id = id,
        ParentId = parentId,
        DocId = DocumentType.SppTemplate,
        Type = ObjectType.Point,
        TypeId = sourceId,
        Sign = sign,
        Koe = coefficient
    };
}