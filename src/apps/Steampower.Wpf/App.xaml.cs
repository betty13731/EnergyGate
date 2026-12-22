using System.Windows;
using System.Windows.Media;
using EnergyGate.Clients.Common.Assets;
using CommunityToolkit.Mvvm.DependencyInjection;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Steampower.Wpf.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Steampower.Wpf;

/// <summary>Конфигурирует WPF-клиент Steampower и поднимает главное окно.</summary>
public partial class App : Application
{

	public App()
	{
		// Регистрируем зависимости до создания главного окна, чтобы его ViewModel
		// и сервисы отчётов были получены из единого контейнера.
		Ioc.Default.ConfigureServices(ConfigureServices());
	}

	private static ServiceProvider ConfigureServices()
	{
		var services = new ServiceCollection();
		var configurationBuilder = new ConfigurationBuilder();
		AddConfigurationHostBuilderExtensions.ConfigureApp(configurationBuilder);
		var configuration = configurationBuilder.Build();
		services.AddSteampowerClientServices(configuration);

		services.AddSingleton<ExcelSaveDialogService>();
		services.AddSingleton<DialogMessageHandler>();
		services.AddSingleton<CalculationWorkflowDialogService>();
		services.AddSingleton<IUiServices, SteampowerUiServices>();
		services.AddSingleton<IReportExportDialogService, WpfReportExportDialogService>();
		services.AddSingleton(sp => new MainWindow
		{
			DataContext = sp.GetRequiredService<MainViewModel>()
		});
		return services.BuildServiceProvider();
	}

	protected override void OnStartup(StartupEventArgs e)
	{
		InitializeIcons();
		base.OnStartup(e);
		_ = Ioc.Default.GetRequiredService<WorkflowCoordinator>();
		// Окно создаётся через DI: code-behind не формирует данные и не содержит бизнес-логики.
		_ = Ioc.Default.GetRequiredService<DialogMessageHandler>();
		var mainWindow = Ioc.Default.GetRequiredService<MainWindow>();
		MainWindow = mainWindow;
		MainWindow.Show();
	}

	private void InitializeIcons()
	{
		var resources = Resources.MergedDictionaries[0];
		resources["AcceptIcon"] = Geometry.Parse(AppIcons.Accept);
		resources["CancelIcon"] = Geometry.Parse(AppIcons.Cancel);
		resources["AddIcon"] = Geometry.Parse(AppIcons.Add);
		resources["EditIcon"] = Geometry.Parse(AppIcons.Edit);
		resources["DeleteIcon"] = Geometry.Parse(AppIcons.Delete);
		resources["ExcelIcon"] = Geometry.Parse(AppIcons.Excel);
		resources["LoadIcon"] = Geometry.Parse(AppIcons.Load);
		resources["ExpandTreeIcon"] = Geometry.Parse(AppIcons.ExpandTree);
		resources["DatabaseIcon"] = Geometry.Parse(AppIcons.Database);
	}
}
