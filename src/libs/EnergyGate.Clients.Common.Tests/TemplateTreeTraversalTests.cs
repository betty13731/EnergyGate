using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TemplateTreeTraversalTests
{
    [TestMethod]
    public void Flatten_PreservesDepthFirstOrderAndResetsLevelForEachRoot()
    {
        var firstRoot = new TemplateNodeModel { Id = 1, Name = "Root 1" };
        var child = new TemplateNodeModel { Id = 2, Name = "Child" };
        child.Children.Add(new TemplateNodeModel { Id = 3, Name = "Grandchild" });
        firstRoot.Children.Add(child);
        var secondRoot = new TemplateNodeModel { Id = 4, Name = "Root 2" };
        var roots = new NodeViewModel[]
        {
            new TemplateNodeViewModel(firstRoot),
            new TemplateNodeViewModel(secondRoot)
        };

        var flattened = TemplateTreeTraversal.Flatten(roots).ToArray();

        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, flattened.Select(item => item.Node.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0 }, flattened.Select(item => item.Level).ToArray());
    }
}
