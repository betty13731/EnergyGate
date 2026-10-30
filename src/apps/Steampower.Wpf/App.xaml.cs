using System.Windows;
using System.Windows.Media;
using EnergyGate.Clients.Common.Assets;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.HostBuilderExtensions;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Messages.Steampower;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Steampower.Wpf.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Steampower.Wpf.ViewModels;

namespace Steampower.Wpf;

/// <summary>Конфигурирует WPF-клиент Steampower и поднимает главное окно.</summary>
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
		services.AddSingleton<IConfiguration>(configuration);

		AddLoggerHostBuilderExtensions.ConfigureLogger(services, configuration);
		AddDbContextHostBuilderExtensions.ConfigureDbContext(services, configuration);
		AddAutoMapperHostBuilderExtensions.ConfigureMapper(services);
		AddSteampowerServicesHostBuilderExtensions.ConfigureSteampowerServices(services, configuration);

		services.AddClientDialogServices();
		services.AddSingleton<IClipboardService, WpfClipboardService>();
		services.AddSteampowerReportServices();
		services.AddSingleton<ExcelSaveDialogService>();
		services.AddSingleton<DialogMessageHandler>();
		services.AddSingleton<CalculationWorkflowDialogService>();
		services.AddSingleton<ISteampowerUiServices, SteampowerUiServices>();
		services.AddSingleton<IReportExportDialogService, WpfReportExportDialogService>();
		services.AddSingleton<IReportExportWorkflow, ReportExportWorkflow>();
		services.AddSingleton<SteampowerViewModel>();
		services.AddSingleton<PortMapViewModel>();
		services.AddSingleton(sp => new MainWindow(sp.GetRequiredService<PortMapViewModel>()) { DataContext = sp.GetRequiredService<SteampowerViewModel>() });
		return services.BuildServiceProvider();
	}

	/// <summary>Очищает расчетный кэш и запускает UI после успешной проверки сервисов.</summary>
	protected override async void OnStartup(StartupEventArgs e)
	{
		InitializeIcons();
		base.OnStartup(e);
		try
		{
			workflowCoordinator = Ioc.Default.GetRequiredService<SteampowerWorkflowCoordinator>();
			var request = new ClearCalculationCacheRequest();
			Ioc.Default.GetRequiredService<IMessenger>().Send(request);
			if (!request.HasReceivedResponse)
				throw new InvalidOperationException("Обработчик ClearCalculationCacheRequest не зарегистрирован в шине сообщений.");
			await request.Response;
		}
		catch (Exception exception)
		{
			MessageBox.Show(
				$"Не удалось очистить кэш расчёта. Приложение не будет запущено, чтобы избежать использования устаревших данных.\n\n{exception.Message}",
				"Ошибка запуска",
				MessageBoxButton.OK,
				MessageBoxImage.Error);
			Shutdown(-1);
			return;
		}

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
		resources["AuditIcon"] = Geometry.Parse(AppIcons.Audit);
		resources["AddIcon"] = Geometry.Parse(AppIcons.Add);
		resources["EditIcon"] = Geometry.Parse(AppIcons.Edit);
		resources["DeleteIcon"] = Geometry.Parse(AppIcons.Delete);
		resources["ExcelIcon"] = Geometry.Parse(AppIcons.Excel);
		resources["LoadIcon"] = Geometry.Parse(AppIcons.Load);
		resources["SaveIcon"] = Geometry.Parse(AppIcons.Save);
		resources["DeleteArchiveIcon"] = Geometry.Parse(AppIcons.DeleteArchive);
		resources["ExpandTreeIcon"] = Geometry.Parse(AppIcons.ExpandTree);
		resources["DatabaseIcon"] = Geometry.Parse(AppIcons.Database);
	}
}
