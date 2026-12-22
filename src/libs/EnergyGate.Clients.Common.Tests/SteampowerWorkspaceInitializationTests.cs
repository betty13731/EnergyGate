using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerWorkspaceInitializationTests
{
    [TestMethod]
    public void WpfTemplateAuditKeepsParentAndHidesUnchangedBranch()
    {
        var scheme = new PortSchemeViewModel(WeakReferenceMessenger.Default, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);
        var audit = new EnergyGate.Core.BusinessLogic.Contracts.CalculationAuditReport(
            new DateTime(2026, 11, 10), "FirstDecade", true, [], [])
        {
            TemplateChanges = [new(100002, "Ввод", "Знак", "+", "-")]
        };
        main.Templates.Load([
            new() { Id = 100001, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Group },
            new() { Id = 100002, ParentId = 100001, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Point }
        ], audit: audit, saved: true);
        var balance = main.Templates.TemplateRoots.Single(row => row.DocId == DocumentType.BalanceTemplate);
        var spp = main.Templates.TemplateRoots.Single(row => row.DocId == DocumentType.SppTemplate);
        var group = (TemplateNodeViewModel)balance.Children.Single();
        var point = group.Children.Single();
        Assert.IsTrue(point.HasAuditDifferences);
        Assert.IsTrue(point.AuditBeforeReplacement);
        Assert.AreEqual(audit.TemplateChanges.Single(), point.AuditRows.Single());
        main.Templates.OnlyAuditChanges = true;
        Assert.IsTrue(balance.VisibleInAudit && balance.IsExpanded);
        Assert.IsTrue(group.VisibleInAudit && group.IsExpanded);
        Assert.IsFalse(spp.VisibleInAudit);
        main.Templates.OnlyAuditChanges = false;
        Assert.IsTrue(spp.VisibleInAudit);
    }

    [TestMethod]
    public void UnifiedWorkspaceDoesNotInitializePortsUntilRequested()
    {
        var scheme = new PortSchemeViewModel(WeakReferenceMessenger.Default, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);

        main.UseUnifiedWorkspace();
        var field = typeof(MainViewModel).GetField("portWorkspace", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var workspace = (Lazy<PortWorkspaceViewModel>)field.GetValue(main)!;
        Assert.IsFalse(workspace.IsValueCreated);
        var sppField = typeof(MainViewModel).GetField("sppReport", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var spp = (Lazy<SppReportViewModel>)sppField.GetValue(main)!;
        Assert.IsFalse(spp.IsValueCreated);
        Assert.IsNotNull(main.PortWorkspace);
    }

    [TestMethod]
    public void WpfNavigationRestoresEachCalculationTabAfterMonitoring()
    {
        var scheme = new PortSchemeViewModel(WeakReferenceMessenger.Default, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);
        foreach (var tab in Enum.GetValues<WorkspaceTab>().Where(t => t != WorkspaceTab.Ports))
        {
            main.SelectedTabIndex = (int)tab;
            main.ShowMonitoringCommand.Execute(null);
            Assert.AreEqual((int)WorkspaceTab.Ports, main.SelectedTabIndex);
            Assert.IsTrue(main.IsMonitoringSectionSelected);
            main.ShowCalculationCommand.Execute(null);
            Assert.AreEqual((int)tab, main.SelectedTabIndex);
            Assert.IsTrue(main.IsCalculationSectionSelected);
        }
    }

    [TestMethod]
    public void UnifiedNavigationSelectionTracksWorkspaceTab()
    {
        var scheme = new PortSchemeViewModel(WeakReferenceMessenger.Default, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);

        main.UseUnifiedWorkspace();
        Assert.AreEqual(1, main.SelectedMainSectionIndex);
        Assert.IsTrue(main.IsCalculationSectionSelected);
        Assert.IsFalse(main.IsMonitoringSectionSelected);
        Assert.AreSame(main, main.ActiveWorkspace);
        Assert.IsTrue(main.CanExpandTree);
        main.ShowArchiveProtection = true;
        main.IsArchiveFrozen = true;
        Assert.IsTrue(main.ShowArchiveProtection);
        Assert.AreEqual(0, main.SelectedCalculationSectionIndex);

        main.SelectedCalculationSectionIndex = 3;
        Assert.AreEqual((int)WorkspaceTab.Points, main.SelectedTabIndex);
        Assert.IsFalse(main.CanExpandTree);
        Assert.IsTrue(main.ShowArchiveProtection);
        main.SelectedCalculationSectionIndex = 2;
        Assert.IsTrue(main.ShowArchiveProtection);
        Assert.AreEqual((int)WorkspaceTab.Input, main.SelectedTabIndex);

        main.ShowMonitoringCommand.Execute(null);
        Assert.AreSame(main.PortWorkspace, main.ActiveWorkspace);
        Assert.AreEqual(0, main.SelectedMainSectionIndex);
        Assert.IsTrue(main.IsMonitoringSectionSelected);
        Assert.IsFalse(main.IsCalculationSectionSelected);
        main.ShowCalculationCommand.Execute(null);
        Assert.AreSame(main, main.ActiveWorkspace);
        Assert.AreEqual((int)WorkspaceTab.Input, main.SelectedTabIndex);
        Assert.IsTrue(main.IsCalculationSectionSelected);

        main.SelectedCalculationSectionIndex = 1;
        Assert.AreEqual((int)WorkspaceTab.Templates, main.SelectedTabIndex);
        Assert.IsTrue(main.IsArchiveFrozen);
        Assert.IsTrue(main.ShowArchiveProtection);
        main.SelectedDate = DateTime.Today.AddMonths(-2);
        Assert.IsFalse(main.IsArchiveFrozen);
        Assert.IsFalse(main.ShowArchiveProtection);
        Assert.IsTrue(main.CanExpandTree);
        main.SelectedCalculationSectionIndex = 3;
        Assert.AreEqual((int)WorkspaceTab.Points, main.SelectedTabIndex);

        main.SelectedTabIndex = (int)WorkspaceTab.UnifiedBalance;
        Assert.AreEqual(1, main.SelectedMainSectionIndex);
        Assert.AreEqual(0, main.SelectedCalculationSectionIndex);
    }

    [TestMethod]
    public void UnifiedTemplateModelStartsWithDatabaseRoot()
    {
        var scheme = new PortSchemeViewModel(WeakReferenceMessenger.Default, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);
        TemplateNodeModel databaseRoot = new()
        {
            Id = 300001,
            DocId = DocumentType.BalanceTotal,
            Type = ObjectType.Object,
            Name = "Дебаланс (Потери)"
        };
        var databaseChild = new TemplateNodeModel
        {
            Id = 300002,
            ParentId = databaseRoot.Id,
            DocId = DocumentType.BalanceTotal,
            Type = ObjectType.Group,
            Name = "Ввода"
        };

        main.Templates.Load([databaseRoot, databaseChild], showFullTemplate: true);
        main.SelectedNode = main.Templates.TemplateRoots[0];

        Assert.AreEqual(1, main.Templates.TemplateRoots.Count);
        Assert.AreEqual(300001, main.Templates.TemplateRoots[0].Id);
        Assert.AreEqual(ObjectType.Object, main.Templates.TemplateRoots[0].Type);
        Assert.AreEqual("Дебаланс (Потери)", main.Templates.SelectedTemplateNodes.Single().Name);
        Assert.IsTrue(main.Templates.AddTemplateNodeCommand.CanExecute(null));
        main.SelectedNode = main.Templates.TemplateRoots[0].Children.Single();
        Assert.IsTrue(main.Templates.AddTemplateNodeCommand.CanExecute(null));
        Assert.IsTrue(main.Templates.MoveNodeCommand.CanExecute(new NodeMoveRequest(main.Templates.TemplateRoots[0].Children.Single(), main.Templates.TemplateRoots[0])));
        Assert.IsTrue(main.Templates.MoveNodeCommand.CanExecute(new NodeMoveRequest(main.Templates.TemplateRoots[0].Children.Single(), null)));
        Assert.IsFalse(main.Templates.MoveNodeCommand.CanExecute(new NodeMoveRequest(main.Templates.TemplateRoots[0], null)));
        Assert.IsFalse(main.Templates.MoveNodeCommand.CanExecute(new NodeMoveRequest(main.Templates.TemplateRoots[0], main.Templates.TemplateRoots[0].Children.Single())));
    }
}
