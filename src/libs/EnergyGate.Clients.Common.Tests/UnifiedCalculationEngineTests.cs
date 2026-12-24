using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class UnifiedCalculationEngineTests
{
    [TestMethod]
    public void UnifiedAudit_OnlyIgnoresNameInheritedFromArchivedMeter()
    {
        var meter = new MeasurementNodeDto { Id = 42, Type = ObjectType.Point, DocId = DocumentType.Points, Name = "Прибор" };
        var point = new MeasurementNodeDto { Id = 101, Type = ObjectType.Point, DocId = DocumentType.SppTemplate,
            TypeId = 42, Name = meter.Name };
        var template = new MeasurementNodeDto { Id = 101, Type = ObjectType.Point, DocId = DocumentType.SppTemplate,
            TypeId = 42, Name = "" };
        Assert.IsEmpty(ArchiveComparisonService.CompareTemplates([meter, point], [template], unified: true));
        Assert.IsTrue(ArchiveComparisonService.CompareTemplates([meter, point], [template]).Single().IsWarning);
        template.Name = "Новое название";
        Assert.IsTrue(ArchiveComparisonService.CompareTemplates([meter, point], [template], unified: true).Single().IsWarning);
        template.Name = "";
        point.Name = "Прежнее название";
        Assert.IsTrue(ArchiveComparisonService.CompareTemplates([meter, point], [template], unified: true).Single().IsWarning);
    }

    [TestMethod]
    public void MeasurementNodeDto_UsesEnumTokensInJsonAndReadsLegacySigns()
    {
        var plus = new MeasurementNodeDto { Sign = "in" };
        var minus = new MeasurementNodeDto { Sign = "-" };
        var reference = new MeasurementNodeDto { Sign = "spr" };

        Assert.AreEqual(TreeSign.Plus, plus.SignValue);
        Assert.AreEqual(TreeSign.Minus, minus.SignValue);
        Assert.AreEqual(TreeSign.Reference, reference.SignValue);
        Assert.AreEqual("in", plus.Sign);
        var json = System.Text.Json.JsonSerializer.Serialize(plus);
        StringAssert.Contains(json, "\"Sign\":\"plus\"");
        Assert.DoesNotContain("SignValue", json);

        var legacyJson = System.Text.Json.JsonSerializer.Deserialize<MeasurementNodeDto>("{\"Sign\":\"spr\"}");
        Assert.IsNotNull(legacyJson);
        Assert.AreEqual(TreeSign.Reference, legacyJson.SignValue);
        Assert.AreEqual("__", legacyJson.Sign);
    }

    [TestMethod]
    public void TreeSchemaContracts_UseEnumTokensAndRenderSignsFromDescriptions()
    {
        var response = new TreeSchemaDto { Sign = TreeSign.Minus };
        var responseJson = System.Text.Json.JsonSerializer.Serialize(response);
        StringAssert.Contains(responseJson, "\"Sign\":\"minus\"");
        Assert.AreEqual("+", TreeSign.Plus.ToDisplaySign());
        Assert.AreEqual("-", response.Sign.ToDisplaySign());
        Assert.AreEqual("__", TreeSign.Reference.ToDisplaySign());

        var createJson = "{\"DocId\":200000,\"ParentId\":1,\"Name\":\"Test\",\"Type\":1,\"Sign\":\"reference\"}";
        var request = System.Text.Json.JsonSerializer.Deserialize<CreateTreeSchemaDto>(createJson);
        Assert.IsNotNull(request);
        Assert.AreEqual(TreeSign.Reference, request.Sign);

        var legacyRequest = System.Text.Json.JsonSerializer.Deserialize<UpdateTreeSchemaDto>(
            "{\"DocId\":200000,\"Id\":2,\"ParentId\":1,\"Name\":\"Test\",\"Type\":1,\"Sign\":\"in\"}");
        Assert.IsNotNull(legacyRequest);
        Assert.AreEqual(TreeSign.Plus, legacyRequest.Sign);
    }

    [TestMethod]
    public void Calculate_UsesRootedUnifiedTreeAndResolvesReferencedPointSources()
    {
        var inputs = new[]
        {
            Point(36, 100),
            Point(29, 60),
            new MeasurementNodeDto { Id = 37, Type = ObjectType.Point, DocId = DocumentType.None, Accounting = 50 },
            new MeasurementNodeDto
            {
                Id = 300001, Name = "Дебаланс (Потери)", Type = ObjectType.Object,
                DocId = DocumentType.None, Tag = "bal"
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
            },
            new MeasurementNodeDto
            {
                Id = 300010, Name = "Отдельный баланс", Type = ObjectType.Object,
                DocId = DocumentType.BalanceTotal
            },
            new MeasurementNodeDto
            {
                Id = 200010, Name = "Отдельный шаблон", Type = ObjectType.Object,
                DocId = DocumentType.SppTemplate
            }
        };

        var unifiedInput = UnifiedCalculationWorkspace.FromUnifiedTree(inputs);
        var rows = UnifiedCalculationEngine.Calculate(unifiedInput).ToDictionary(node => node.Id);

        Assert.HasCount(6, unifiedInput.TreeNodes);
        Assert.HasCount(2, unifiedInput.Points);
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

        Assert.IsEmpty(UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromUnifiedTree(nodes)));
    }

    [TestMethod]
    public void Calculate_BalanceTaggedPointUsesParentRuleWithoutFixedNodeId()
    {
        var input = new[]
        {
            new MeasurementNodeDto { Id = 5, Name = "Дебаланс", Type = ObjectType.Object, DocId = DocumentType.None },
            new MeasurementNodeDto { Id = 20, ParentId = 5, Name = "Расчётная группа", Type = ObjectType.Group,
                DocId = DocumentType.BalanceTemplate, Sign = "+", Tag = "bal" },
            new MeasurementNodeDto { Id = 21, ParentId = 20, Name = "Точка", Type = ObjectType.Point,
                DocId = DocumentType.BalanceTemplate, TypeId = 36, Sign = "+", Koe = 2 },
            new MeasurementNodeDto { Id = 36, Name = "Источник", Type = ObjectType.Point,
                DocId = DocumentType.Points, Accounting = 100, Coefficient = 1.2 }
        };

        var rows = UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromUnifiedTree(input))
            .ToDictionary(node => node.Id);

        Assert.AreEqual(120d, rows[21].Ap);
        Assert.AreEqual(240d, rows[20].BalP);
        Assert.AreEqual(240d, rows[5].TotalValue);
    }

    [TestMethod]
    public void Calculate_BalanceWithoutBothSignsUsesAvailableSideLikeLegacyUnifiedCalculation()
    {
        var nodes = new[]
        {
            new MeasurementNodeDto
            {
                Id = 300001, Name = "Дебаланс", Type = ObjectType.Object,
                DocId = DocumentType.BalanceTotal
            },
            new MeasurementNodeDto
            {
                Id = 100001, ParentId = 300001, Name = "Потребители", Type = ObjectType.Group,
                DocId = DocumentType.BalanceTemplate, Sign = "+"
            },
            new MeasurementNodeDto
            {
                Id = 100002, ParentId = 100001, Name = "Приход", Type = ObjectType.Point,
                DocId = DocumentType.BalanceTemplate, TypeId = 36, Sign = "+"
            },
            new MeasurementNodeDto
            {
                Id = 36, Name = "Источник", Type = ObjectType.Point,
                DocId = DocumentType.Points, Accounting = 100, Coefficient = 1
            }
        };

        var unified = UnifiedCalculationEngine.Calculate(UnifiedCalculationWorkspace.FromUnifiedTree(nodes))
            .ToDictionary(node => node.Id);
        Assert.AreEqual(100d, unified[100001].BalP);
        Assert.AreEqual(100d, unified[100001].TotalValue);
    }

}
