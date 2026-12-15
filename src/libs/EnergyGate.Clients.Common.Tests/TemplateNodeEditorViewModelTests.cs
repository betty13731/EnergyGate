using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TemplateNodeEditorViewModelTests
{
    [TestMethod]
    public void Constructor_MapsTemplateAndAvailablePoints()
    {
        var template = new TemplateNodeModel
        {
            Name = "Template point",
            Type = ObjectType.Point,
            TypeId = 12,
            TypeIdT = 13
        };
        var point = new WorkspaceNodeModel
        {
            Id = 12,
            Name = "Meter",
            Address = "400",
            Caption = "Device"
        };

        var viewModel = new TemplateNodeEditorViewModel(template, DocumentType.SppTemplate, [point]);

        Assert.AreEqual("Template point", viewModel.Name);
        Assert.AreEqual(12, viewModel.SelectedPointId);
        Assert.AreEqual(13, viewModel.SelectedPointIdT);
        Assert.AreEqual("Meter", viewModel.Points.Single(option => option.Id == 12).Name);
        Assert.IsTrue(viewModel.Points.Single(option => option.Id == 13).IsMissing);
    }

    [TestMethod]
    public void Constructor_CanClearTemplateNameForNewNode()
    {
        var template = new TemplateNodeModel { Name = "Copied name" };

        var viewModel = new TemplateNodeEditorViewModel(template, DocumentType.BalanceTemplate, [], clearName: true);

        Assert.AreEqual(string.Empty, viewModel.Name);
    }
}
