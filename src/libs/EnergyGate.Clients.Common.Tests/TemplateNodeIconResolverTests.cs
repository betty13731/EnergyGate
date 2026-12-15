using EnergyGate.Clients.Common.Models.Steampower;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TemplateNodeIconResolverTests
{
    [TestMethod]
    public void ResolveNodeIcon_MapsSignsAndExpansionState()
    {
        Assert.AreEqual(TemplateNodeIconKind.Add, TemplateNodeIconResolver.ResolveNodeIcon("+", false));
        Assert.AreEqual(TemplateNodeIconKind.Delete, TemplateNodeIconResolver.ResolveNodeIcon("-", false));
        Assert.AreEqual(TemplateNodeIconKind.Information, TemplateNodeIconResolver.ResolveNodeIcon("__", false));
        Assert.AreEqual(TemplateNodeIconKind.Folder, TemplateNodeIconResolver.ResolveNodeIcon("", false));
        Assert.AreEqual(TemplateNodeIconKind.OpenFolder, TemplateNodeIconResolver.ResolveNodeIcon("", true));
        Assert.AreEqual(TemplateNodeIconKind.Folder, TemplateNodeIconResolver.ResolveNodeIcon("other", true));
    }

    [TestMethod]
    public void ResolveSignIcon_ReturnsNoIconForNonActionSigns()
    {
        Assert.IsNull(TemplateNodeIconResolver.ResolveSignIcon(""));
        Assert.IsNull(TemplateNodeIconResolver.ResolveSignIcon("other"));
    }
}
