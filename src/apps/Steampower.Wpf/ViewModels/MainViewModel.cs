using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.ViewModels;

public class MainViewModel(ISteampowerUiServices uiServices, IMessenger messenger)
    : SteampowerViewModel(uiServices, messenger);

