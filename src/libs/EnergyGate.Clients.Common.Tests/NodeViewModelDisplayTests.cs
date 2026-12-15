using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class NodeViewModelDisplayTests
{
    [TestMethod]
    public void ReportRowEmphasis_TracksNodeTypeChanges()
    {
        var node = new TemplateNodeViewModel(new TemplateNodeModel { Type = ObjectType.Object });
        var changedProperties = new List<string?>();
        node.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        Assert.IsFalse(node.IsReportRowEmphasized);

        node.Type = ObjectType.Point;

        Assert.IsTrue(node.IsReportRowEmphasized);
        Assert.IsTrue(changedProperties.Contains(nameof(NodeViewModel.IsReportRowEmphasized)));

        changedProperties.Clear();
        node.Type = ObjectType.Object;

        Assert.IsFalse(node.IsReportRowEmphasized);
        Assert.IsTrue(changedProperties.Contains(nameof(NodeViewModel.IsReportRowEmphasized)));
    }

    [TestMethod]
    public void ReportRowEmphasis_TracksChildChanges()
    {
        var node = new TemplateNodeViewModel(new TemplateNodeModel { Type = ObjectType.Object });
        var child = new TemplateNodeViewModel(new TemplateNodeModel { Type = ObjectType.Point });
        var changedProperties = new List<string?>();
        node.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        node.AddChild(child);

        Assert.IsTrue(node.IsReportRowEmphasized);
        Assert.IsTrue(changedProperties.Contains(nameof(NodeViewModel.IsReportRowEmphasized)));

        changedProperties.Clear();
        node.RemoveChild(child);

        Assert.IsFalse(node.IsReportRowEmphasized);
        Assert.IsTrue(changedProperties.Contains(nameof(NodeViewModel.IsReportRowEmphasized)));
    }
}
