using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SteampowerWorkspaceInitializationTests
{
    [TestMethod]
    [DoNotParallelize]
    public async Task WpfCalculationAuditIsAttachedWithoutUnifiedWorkspace()
    {
        var messenger = WeakReferenceMessenger.Default;
        var scheme = new PortSchemeViewModel(messenger, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);
        var recipient = new object();
        var available = new DatabaseAvailabilityDto { ConnectionStatus = new() { ObjStatus = Status.Success } };
        try
        {
            messenger.Register<CheckDatabaseAvailabilityRequest>(recipient, (_, request) => request.Reply([available, available]));
            messenger.Register<SteampowerGetVirtualPortsRequest>(recipient, (_, request) => request.Reply(Array.Empty<VirtualPortDto>()));
            messenger.Register<SteampowerPeriodPrecheckRequest>(recipient, (_, request) =>
                request.Reply(new SteampowerPeriodPrecheckResult(true, true, true, true)));
            messenger.Register<SteampowerLoadPeriodRequest>(recipient, (_, request) => request.Reply(new SteampowerLoadPeriodResult
            {
                Period = request.Period,
                StructureChoice = CalculationStructureChoice.StoredArchive,
                HasArchive = true,
                IsFrozen = true,
                RawWorkspace =
                [
                    new() { Id = 100001, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Group },
                    new() { Id = 100002, ParentId = 100001, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Point, TypeId = 261 },
                    new() { Id = 261, DocId = DocumentType.Points, Type = ObjectType.Point }
                ],
                Audit = new CalculationAuditReport(request.Period.Date, request.Period.Choice.ToString(), true, [],
                [
                    new(100001, "Группа", "BalanceTemplate", "BalP", 1, 2, 1),
                    new(261, "Точка", "Points", "Accounting", 1, 2, 1)
                ])
            }));
            messenger.Register<LoadInputWorkspaceRequest>(recipient, (_, request) =>
                request.Reply(new InputWorkspace([], new CalculationAuditReport(
                    request.Period.Date, request.Period.Choice.ToString(), true, [], []))));

            await main.LoadCommand.ExecuteAsync(null);

            Assert.AreEqual("Баланс", main.AllNodes.Single(node => node.Id == 100001).AuditRows.Single().Field);
            Assert.AreEqual("Учёт", main.AllNodes.Single(node => node.Id == 100002).AuditRows.Single().Field);
            Assert.AreEqual("Учёт", main.PointNodes.Single().AuditRows.Single().Field);
        }
        finally { messenger.UnregisterAll(recipient); }
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task UnfrozenArchiveWaitsForTheCalculationAction()
    {
        var messenger = WeakReferenceMessenger.Default;
        var scheme = new PortSchemeViewModel(messenger, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);
        var period = ReportPeriod.Resolve(DateTime.Today.AddMonths(-2), ArchivePeriod.Monthly, DateTime.Today);
        main.SelectedDate = period.Date;
        main.SelectedChoice = period.Choice;

        var recipient = new object();
        var requests = new List<SteampowerLoadPeriodRequest>();
        var available = new DatabaseAvailabilityDto { ConnectionStatus = new() { ObjStatus = Status.Success } };
        try
        {
            messenger.Register<CheckDatabaseAvailabilityRequest>(recipient, (_, request) => request.Reply([available, available]));
            messenger.Register<SteampowerGetVirtualPortsRequest>(recipient, (_, request) =>
                request.Reply(Array.Empty<VirtualPortDto>()));
            messenger.Register<SteampowerPeriodPrecheckRequest>(recipient, (_, request) =>
                request.Reply(new SteampowerPeriodPrecheckResult(true, false, false)));
            messenger.Register<SteampowerLoadPeriodRequest>(recipient, (_, request) =>
            {
                requests.Add(request);
                request.Reply(new SteampowerLoadPeriodResult
                {
                    Period = request.Period,
                    StructureChoice = CalculationStructureChoice.CurrentTree,
                    HasArchive = true,
                    SaveNewArchive = true,
                    SummaryMessage = "Успешно — расчёт сохранён."
                });
            });
            messenger.Register<LoadInputWorkspaceRequest>(recipient, (_, request) =>
                request.Reply(new InputWorkspace([], new CalculationAuditReport(
                    request.Period.Date, request.Period.Choice.ToString(), true, [], []))));

            await main.LoadCommand.ExecuteAsync(null);

            Assert.IsTrue(main.HasArchiveForSelectedPeriod);
            Assert.IsFalse(main.IsArchiveFrozen);
            Assert.AreEqual("Выбрать действие", main.PeriodActionText);
            Assert.IsEmpty(requests, "Выбор периода не должен сам открывать или пересчитывать незамороженный архив.");
            StringAssert.Contains(main.Message, "Архив найден. Выберите действие");

            await main.CalculateAndSaveCommand.ExecuteAsync(null);

            Assert.HasCount(1, requests);
            Assert.IsTrue(requests[0].Publish);
            Assert.IsFalse(requests[0].UnifiedCalculation);
        }
        finally { messenger.UnregisterAll(recipient); }
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task ArchiveViewAndPeriodChangesDoNotPublish()
    {
        var messenger = WeakReferenceMessenger.Default;
        var scheme = new PortSchemeViewModel(messenger, NullLogger<PortSchemeViewModel>.Instance);
        var main = new MainViewModel(null!, new ConfigurationBuilder().Build(),
            NullLogger<PortWorkspaceViewModel>.Instance, scheme);
        main.UseUnifiedWorkspace();
        var original = ReportPeriod.Current(DateTime.Today);
        var dateF = new DateTime(2026, 11, 27, 14, 20, 30);
        var recipient = new object();
        var requests = new List<SteampowerLoadPeriodRequest>();
        var loadedPeriod = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        main.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.IsBusy) && !main.IsBusy && main.SelectedPeriod != original)
                loadedPeriod.TrySetResult();
        };

        try
        {
            var available = new DatabaseAvailabilityDto { ConnectionStatus = new() { ObjStatus = Status.Success } };
            messenger.Register<CheckDatabaseAvailabilityRequest>(recipient, (_, request) => request.Reply([available, available]));
            messenger.Register<SteampowerPeriodPrecheckRequest>(recipient, (_, request) =>
                request.Reply(new SteampowerPeriodPrecheckResult(request.Period == original, false, false, request.Period == original)
                {
                    DateF = request.Period == original ? dateF : null
                }));
            messenger.Register<SteampowerLoadPeriodRequest>(recipient, (_, request) =>
            {
                requests.Add(request);
                request.Reply(new SteampowerLoadPeriodResult
                {
                    Period = request.Period,
                    HasArchive = true,
                    DateF = dateF,
                    IsFrozen = !request.Publish,
                    SaveNewArchive = request.Publish,
                    RawWorkspace = [new() { Id = 100001, DocId = DocumentType.BalanceTemplate, Type = ObjectType.Group }],
                    UnifiedWorkspace =
                    [
                        new() { Id = 300001, Name = "Дебаланс", DocId = DocumentType.BalanceTotal, Type = ObjectType.Object },
                        new() { Id = 100001, ParentId = 300001, Name = "Ввод", DocId = DocumentType.BalanceTemplate,
                            Type = ObjectType.Group, Sign = "+" },
                        new() { Id = 100002, ParentId = 100001, Name = "Точка", DocId = DocumentType.BalanceTemplate,
                            Type = ObjectType.Point, Sign = "+", Ap = 100, ApPPlus = 100 }
                    ],
                    SummaryMessage = request.Publish ? "Успешно — расчёт сохранён." : "Архив открыт."
                });
            });
            messenger.Register<LoadInputWorkspaceRequest>(recipient, (_, request) =>
                request.Reply(requests.LastOrDefault()?.Publish == true
                    ? Task.FromException<InputWorkspace>(new InvalidOperationException("Чтение недоступно"))
                    : Task.FromResult(new InputWorkspace([new MeasurementNodeDto { Id = 100002, Type = ObjectType.Point }],
                        new CalculationAuditReport(request.Period.Date, request.Period.Choice.ToString(), request.Period == original, [], [])))));

            await main.LoadCommand.ExecuteAsync(null);
            await main.RefreshCommand.ExecuteAsync(null);
            Assert.AreEqual(2, requests.Count);
            Assert.IsTrue(requests.All(request => !request.Publish));
            Assert.IsTrue(main.IsArchiveFrozen);
            Assert.AreEqual(dateF, main.ArchiveDateF);
            Assert.HasCount(1, main.AllNodes);
            StringAssert.Contains(main.UnifiedStatus, "загружен из архива");
            Assert.HasCount(3, main.UnifiedRows);
            Assert.IsTrue(main.UnifiedNodes.Where(node => node.HasChildren).All(node => node.IsExpanded));
            Assert.IsFalse(main.CalculateAndSaveCommand.CanExecute(null));

            main.SelectedDate = original.Date.AddMonths(-2);
            await loadedPeriod.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.AreEqual(2, requests.Count);
            Assert.IsFalse(main.HasArchiveForSelectedPeriod);
            Assert.IsNull(main.ArchiveDateF);
            Assert.IsEmpty(main.AllNodes);
            Assert.IsEmpty(main.UnifiedRows);
            StringAssert.Contains(main.UnifiedStatus, "Архива нет");
            Assert.HasCount(1, main.InputNodes);
            StringAssert.Contains(main.Message, "Архива нет");
            Assert.IsTrue(main.CalculateAndSaveCommand.CanExecute(null));

            await main.CalculateAndSaveCommand.ExecuteAsync(null);
            Assert.AreEqual(3, requests.Count);
            Assert.IsTrue(requests[^1].Publish);
            Assert.AreEqual(dateF, main.ArchiveDateF);
            StringAssert.Contains(main.UnifiedStatus, "сохранён в архив");
            StringAssert.Contains(main.Message, "Успешно — расчёт сохранён.");
            StringAssert.Contains(main.Message, "Не удалось загрузить ввод данных");
        }
        finally { messenger.UnregisterAll(recipient); }
    }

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
