using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Abstractions;
using EnergyGate.Clients.Common.ViewModels;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class SchemePointSelectionTests
{
    [TestMethod]
    public void CreatePointSelectionFromSurface_NormalizesCoordinatesForSelectedPort()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectedPort = new DeviceItemViewModel(new DeviceItem
        {
            Description = "Port",
            Status = new ObjectStatus()
        });
        viewModel.PageWidth = 200;
        viewModel.PageHeight = 100;

        var selection = viewModel.CreatePointSelectionFromSurface(50, 25);

        Assert.IsNotNull(selection);
        Assert.AreEqual(0.25, selection.X);
        Assert.AreEqual(0.25, selection.Y);
    }

    [TestMethod]
    public void CreatePointSelectionFromSurface_ReturnsNullWithoutSelectionOrValidPageSize()
    {
        var viewModel = CreateViewModel();
        Assert.IsNull(viewModel.CreatePointSelectionFromSurface(50, 25));

        viewModel.SelectedPort = new DeviceItemViewModel(new DeviceItem
        {
            Description = "Port",
            Status = new ObjectStatus()
        });
        viewModel.PageWidth = 0;

        Assert.IsNull(viewModel.CreatePointSelectionFromSurface(50, 25));
    }

    private static PortSchemeViewModel CreateViewModel() => new(
        WeakReferenceMessenger.Default,
        NullLogger<PortSchemeViewModel>.Instance);
}
