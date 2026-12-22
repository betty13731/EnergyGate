using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerPointAuditTests
{
    [TestMethod]
    [DataRow(null, 0f, false)]
    [DataRow(null, 1f, true)]
    [DataRow(1.0, 0f, true)]
    [DataRow(1.0, 1f, false)]
    public void CompareConstant(double? archived, float current, bool changed)
    {
        var service = new ArchiveComparisonService(new SteampowerWorkspaceDataService(null!, null!, null!));
        var node = new MeasurementNodeDto { Id = 261, Type = ObjectType.Point, DocId = DocumentType.Points, Cnst = archived };
        var device = new SteampowerDevicePoint(new() { Id = 261, Cnst = current }, "COM1", 1);
        var rows = service.CompareArchivedPointState([node], [device]);
        Assert.AreEqual(changed, rows.Any(row => row.Field == "Константа"));
    }

    [TestMethod]
    public void TemplateAuditSeparatesSettingsAndIgnoresReadings()
    {
        var old = new MeasurementNodeDto { Id = 100241, DocId = DocumentType.BalanceTemplate, Koe = 1, Ap = 10 };
        var current = new MeasurementNodeDto { Id = 100241, DocId = DocumentType.BalanceTemplate, Koe = 2, Code1C = "TEST", Ap = 20 };
        var rows = ArchiveComparisonService.CompareTemplates([old], [current]);
        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual("Коэффициент", rows.Single(row => row.IsDifference).Field);
        Assert.AreEqual("Код 1С", rows.Single(row => row.IsWarning).Field);
        var template = new TemplateNodeViewModel(new TemplateNodeModel { Id = 100241, Type = ObjectType.Point, TypeId = 261 });
        template.PointAddress = "568470";
        Assert.AreEqual("100241 • 261/568470", template.AuditIdentity);
    }

    [TestMethod]
    public void TemplateAuditShowsRemovedBranchAtSurvivingParent()
    {
        MeasurementNodeDto Node(int id, int parent) => new() { Id = id, ParentId = parent, DocId = DocumentType.BalanceTemplate };
        var rows = ArchiveComparisonService.CompareTemplates(
            [Node(1, 0), Node(2, 1), Node(3, 2)], [Node(1, 0), Node(4, 1)]);
        Assert.AreEqual(2, rows.Count(row => row.PointId == 1));
        Assert.AreEqual(1, rows.Count(row => row.PointId == 4));
    }

    [TestMethod]
    public void UnifiedAuditMatchesCalculationByRowAndEachPointBySource()
    {
        var first = new WorkspaceNodeViewModel(new WorkspaceNodeModel { Id = 100241, Type = ObjectType.Point, TypeId = 261 });
        var second = new WorkspaceNodeViewModel(new WorkspaceNodeModel { Id = 200964, Type = ObjectType.Point, TypeIdT = 261 });
        var group = new WorkspaceNodeViewModel(new WorkspaceNodeModel { Id = 100400, Type = ObjectType.Group });
        var nodes = new[] { first, second, group };
        var audit = new CalculationAuditReport(new DateTime(2026, 12, 10), "FirstDecade", true, [],
            [new(261, "A", "Points", "EnergyStart", 3866, 3865, -1),
             new(100400, "B", "BalanceTemplate", "BalP", 1, null, null)],
            PointStateChanges: [new(261, "A", "Имя", "A", "C", true)]);

        PointsViewModel.BindAuditRows([], audit, true, nodes);
        Assert.AreEqual(2, first.AuditRows.Count);
        Assert.IsTrue(first.AuditRows.SequenceEqual(second.AuditRows));
        Assert.AreEqual("Баланс", group.AuditRows.Single().Field);
        Assert.IsTrue(group.AuditBeforeReplacement);
        PointsViewModel.BindAuditRows([], null, false, nodes);
        Assert.IsFalse(nodes.Any(row => row.HasAuditChanges));
    }

    [TestMethod]
    public void AuditGroupsPointFieldsAndKeepsMissingPointsOutsideCalculation()
    {
        var point = new WorkspaceNodeViewModel(new WorkspaceNodeModel { Id = 261 });
        var audit = new CalculationAuditReport(new DateTime(2026, 12, 10), "FirstDecade", true, [],
            [new(261, "A", "Points", "EnergyEnd", null, 0, null),
             new(261, "A", "Points", "Accounting", 0, 0, 0),
             new(300001, "B", "Totals", "Accounting", 1, 2, 1)],
            PointStateChanges: [new(261, "A", "Константа", "∅", "0"), new(262, "C", "Имя", "C", "D", true)]);

        var extra = PointsViewModel.BindAuditRows([point], audit, true);
        Assert.AreEqual(2, point.AuditRows.Count);
        Assert.AreEqual("0", point.AuditRows[0].CurrentValue);
        Assert.IsTrue(point.HasAuditDifferences);
        Assert.IsTrue(point.AuditBeforeReplacement);
        Assert.AreEqual(262, extra.Single().Id);
        Assert.IsTrue(extra.Single().HasAuditChanges);
        Assert.IsFalse(extra.Single().HasAuditDifferences);

        Assert.AreEqual(0, PointsViewModel.BindAuditRows([point], null, false).Count);
        Assert.IsFalse(point.HasAuditChanges);
        Assert.IsFalse(point.AuditBeforeReplacement);
    }
}