using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TemplateTreeBuilderTests
{
    [TestMethod]
    public void BuildUnified_PreservesDatabaseOrderForPointAndGroupSiblings()
    {
        var rows = new[]
        {
            new TemplateNodeModel { Id = 300001, DocId = DocumentType.BalanceTotal, Type = ObjectType.Group, Name = "Дебаланс" },
            new TemplateNodeModel { Id = 100004, ParentId = 300001, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Group, Name = "ТЭЦ" },
            new TemplateNodeModel { Id = 100005, ParentId = 100004, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Point, Name = "ф16 ТОСК" },
            new TemplateNodeModel { Id = 100006, ParentId = 100004, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Group, Name = "ф19" }
        };

        var roots = TemplateTreeBuilder.Build(rows, [], unified: true);

        Assert.AreEqual(300001, roots[0].Id);
        Assert.AreEqual(0, roots[0].ParentId);
        var children = roots[0].Children.Single().Children;
        CollectionAssert.AreEqual(new[] { 100005, 100006 }, children.Select(node => node.Id).ToArray());
    }

    [TestMethod]
    public void BuildUnified_ReturnsAllDatabaseRootRows()
    {
        var rows = new[]
        {
            new TemplateNodeModel { Id = 300001, DocId = DocumentType.BalanceTotal, Type = ObjectType.Group, Name = "Дебаланс" },
            new TemplateNodeModel { Id = 300014, DocId = DocumentType.BalanceTotal, Type = ObjectType.Group, Name = "Подстанции" }
        };

        var roots = TemplateTreeBuilder.Build(rows, [], unified: true);

        CollectionAssert.AreEqual(new[] { 300001, 300014 }, roots.Select(node => node.Id).ToArray());
        Assert.IsTrue(roots.All(root => root.ParentId == 0));
    }

    [TestMethod]
    public void Build_UsesAlternatePointIdAndDoesNotRepeatResolvedPointName()
    {
        var template = new TemplateNodeModel
        {
            Id = 11,
            DocId = DocumentType.BalanceTemplate,
            Type = ObjectType.Point,
            Name = "Котельная",
            TypeIdT = 42,
            Caption = "Счётчик"
        };
        var point = new WorkspaceNodeViewModel(new WorkspaceNodeModel
        {
            Id = 42,
            Name = "Котельная",
            Address = "CA-01"
        });

        var node = TemplateTreeBuilder.Build([template], [point])[0].Children.OfType<TemplateNodeViewModel>().Single();

        Assert.AreEqual("[ID/CA:42/CA-01 Счётчик]", node.PointInfo);
    }

    [TestMethod]
    public void Build_IncludesResolvedPointNameWhenItDiffersFromTemplateName()
    {
        var template = new TemplateNodeModel
        {
            Id = 11,
            DocId = DocumentType.BalanceTemplate,
            Type = ObjectType.Point,
            Name = "Моя строка",
            TypeId = 42,
            Caption = "Счётчик"
        };
        var point = new WorkspaceNodeViewModel(new WorkspaceNodeModel
        {
            Id = 42,
            Name = "Котельная",
            Address = "CA-01"
        });

        var node = TemplateTreeBuilder.Build([template], [point])[0].Children.OfType<TemplateNodeViewModel>().Single();

        Assert.AreEqual("[ID/CA:42/CA-01, Котельная Счётчик]", node.PointInfo);
    }
}
