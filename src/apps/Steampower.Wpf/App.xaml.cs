using System.Windows;
using CommunityToolkit.Mvvm.DependencyInjection;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using Steampower.Wpf.Services;
using Steampower.Wpf.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Steampower.Wpf;

public partial class App : Application
{
	private SteampowerWorkflowCoordinator? workflowCoordinator;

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

		AddLoggerHostBuilderExtensions.ConfigureLogger(services, configuration);
		AddDbContextHostBuilderExtensions.ConfigureDbContext(services, configuration);
		AddAutoMapperHostBuilderExtensions.ConfigureMapper(services);
		AddSteampowerServicesHostBuilderExtensions.ConfigureSteampowerServices(services, configuration);

		services.AddClientDialogServices();
		services.AddSingleton<IClipboardService, WpfClipboardService>();
		services.AddSingleton<ISteampowerReportExportService, ExcelExportService>();
		services.AddSingleton<ExcelSaveDialogService>();
		services.AddSingleton(new EmailReportService(configuration));
		services.AddSingleton<DialogMessageHandler>();
		services.AddSingleton<CalculationWorkflowDialogService>();
		services.AddSingleton<ISteampowerUiServices, SteampowerUiServices>();
		services.AddSingleton<MainViewModel>();
		services.AddSingleton(sp => new MainWindow { DataContext = sp.GetRequiredService<MainViewModel>() });
		return services.BuildServiceProvider();
	}

	protected override void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		// Окно создаётся через DI: code-behind не формирует данные и не содержит бизнес-логики.
		_ = Ioc.Default.GetRequiredService<DialogMessageHandler>();
		workflowCoordinator = Ioc.Default.GetRequiredService<SteampowerWorkflowCoordinator>();
		var mainWindow = Ioc.Default.GetRequiredService<MainWindow>();
		MainWindow = mainWindow;
		MainWindow.Show();
	}
}
