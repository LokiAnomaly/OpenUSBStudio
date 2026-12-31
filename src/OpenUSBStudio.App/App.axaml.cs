// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Persistence;
using OpenUSBStudio.Presentation;
using OpenUSBStudio.Services;
using OpenUSBStudio.UsbIds;
using OpenUSBStudio.Win32;

namespace OpenUSBStudio.Desktop;

public partial class App : Application
{
    private IHost? _host;
    private ILogger<App>? _log;
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private MainWindow? _window;
    private TrayController? _tray;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            Dispatcher.UIThread.UnhandledException += OnUnhandledException;
            _host = BuildHost();
            _log = _host.Services.GetRequiredService<ILogger<App>>();
            _window = _host.Services.GetRequiredService<MainWindow>();
            _host.Services.GetRequiredService<WindowUserInterface>().Window = _window;
            _window.Opened += OnFirstOpened;
            desktop.Exit += (_, _) =>
            {
                _tray?.Dispose();
                _host.Dispose();
            };
            desktop.MainWindow = _window;
        }
        base.OnFrameworkInitializationCompleted();
    }

    private async void OnFirstOpened(object? sender, EventArgs e)
    {
        // Opened is raised again when the window comes back from the tray.
        _window!.Opened -= OnFirstOpened;
        var services = _host!.Services;
        try
        {
            await services.GetRequiredService<Database>().MigrateAsync();
            var navigation = services.GetRequiredService<INavigationService>();
            var monitor = services.GetRequiredService<LiveMonitorViewModel>();
            _tray = new TrayController(this, _window, () => monitor.MinimizeToTray, () => _desktop!.Shutdown());
            _log!.LogInformation("Started");

            if (Program.SmokeTest)
            {
                await RunSmokeTestAsync(_window, navigation);
                return;
            }
            navigation.CurrentChanged += async (_, _) => await ActivateAsync(navigation.Current);
            // Lists of what is connected refresh themselves when a change is recorded.
            services.GetRequiredService<MonitorService>().Recorded += _ => Dispatcher.UIThread.Post(async () =>
            {
                if (navigation.Current.Id is PageId.Overview or PageId.Inventory or PageId.Topology)
                    await ActivateAsync(navigation.Current);
            });
            await monitor.RestoreAsync();
            _ = services.GetRequiredService<UpdateViewModel>().RestoreAsync(); // the network must not delay the window
            await ActivateAsync(navigation.Current);
        }
        catch (Exception ex)
        {
            _log?.LogCritical(ex, "Start-up failed");
            Console.Error.WriteLine(ex);
            if (Program.SmokeTest) _desktop!.Shutdown(1);
            else _window.ShowError("OpenUSB Studio could not start: " + ex.Message);
        }
    }

    private static IHost BuildHost()
    {
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "unknown";
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenUSBStudio");
        Directory.CreateDirectory(data);

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddDebug();
        builder.Logging.AddProvider(new FileLoggerProvider(Path.Combine(data, "logs")));

        var services = builder.Services;
        services.AddSingleton(new Database(SqliteConnectionFactory.ForFile(Path.Combine(data, "history.db"))));
        services.AddSingleton<IObservationRepository, ObservationRepository>();
        services.AddSingleton<IEventRepository, EventRepository>();
        services.AddSingleton<IFindingRepository, FindingRepository>();
        services.AddSingleton<ICorrelationRepository, CorrelationRepository>();
        services.AddSingleton<ISettingsRepository, SettingsRepository>();
        services.AddSingleton<IHistoryMaintenance>(s => s.GetRequiredService<Database>());

        services.AddSingleton<IDeviceSource, DeviceSource>();
        services.AddSingleton(UsbIdDatabase.Load(Path.Combine(data, "usb.ids")));
        services.AddSingleton<DeviceInventoryService>();

        services.AddSingleton<WindowUserInterface>();
        services.AddSingleton<IUserInterface>(s => s.GetRequiredService<WindowUserInterface>());
        services.AddSingleton<INavigator>(s => new DeferredNavigator(s));
        services.AddSingleton<DeviceSelection>();
        services.AddSingleton<InventoryViewModel>();
        services.AddSingleton<IVolumeSource, VolumeSource>();
        services.AddSingleton<SpeedTestService>();
        services.AddSingleton<SpeedTestViewModel>();
        services.AddSingleton(new UpdateService(new HttpClient { Timeout = TimeSpan.FromSeconds(15) }, version));
        services.AddSingleton<UpdateViewModel>();
        services.AddSingleton(s => new AboutViewModel(version, data, s.GetRequiredService<IHistoryMaintenance>(),
            s.GetRequiredService<DeviceInventoryService>(), s.GetRequiredService<UpdateViewModel>(),
            s.GetRequiredService<IUserInterface>()));
        services.AddSingleton<DeviceControl>();
        services.AddSingleton<IDeviceControl>(s => s.GetRequiredService<DeviceControl>());
        services.AddSingleton<IDeviceRemover>(s => s.GetRequiredService<DeviceControl>());
        services.AddSingleton<IStorageLogCleaner, StorageLogCleaner>();
        services.AddSingleton<DeviceCleanupService>();
        services.AddSingleton<DeviceManagementService>();
        services.AddSingleton<DiagnosticsService>();
        services.AddSingleton<DiagnosticsViewModel>();
        services.AddSingleton<OverviewViewModel>();
        services.AddSingleton<IEventLogReader, EventLogReader>();
        services.AddSingleton<StorageHistoryService>();
        services.AddSingleton<StorageHistoryViewModel>();
        services.AddSingleton<IDeviceNotifications, DeviceNotifications>();
        services.AddSingleton(new RollingLog(Path.Combine(data, "device-events.csv")));
        services.AddSingleton(s => new MonitorService(s.GetRequiredService<IDeviceNotifications>(),
            s.GetRequiredService<IDeviceSource>(), s.GetRequiredService<IEventRepository>(),
            s.GetRequiredService<RollingLog>()));
        services.AddSingleton<LiveMonitorViewModel>();
        services.AddSingleton<ITopologySource, TopologySource>();
        services.AddSingleton<TopologyService>();
        services.AddSingleton<TopologyViewModel>();
        services.AddSingleton<InspectorViewModel>();

        services.AddSingleton<INavigationService>(s => new NavigationService(ModuleCatalog.Create(version,
            s.GetRequiredService<InventoryViewModel>(), s.GetRequiredService<TopologyViewModel>(),
            s.GetRequiredService<InspectorViewModel>(), s.GetRequiredService<LiveMonitorViewModel>(), s.GetRequiredService<StorageHistoryViewModel>(), s.GetRequiredService<DiagnosticsViewModel>(),
            s.GetRequiredService<OverviewViewModel>(), s.GetRequiredService<SpeedTestViewModel>(),
            s.GetRequiredService<AboutViewModel>())));
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<MainWindow>();
        return builder.Build();
    }

    /// <summary>Pages need to navigate, and navigation needs the pages.</summary>
    private sealed class DeferredNavigator(IServiceProvider services) : INavigator
    {
        public void NavigateTo(PageId id) => services.GetRequiredService<INavigationService>().NavigateTo(id);
    }

    private async Task ActivateAsync(PageViewModel page)
    {
        _log?.LogInformation("Page: {Page}", page.Id);
        try { await page.LoadAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            _log?.LogError(e, "Loading {Page} failed", page.Id);
            _window?.Notify(Severity.Critical, page.Title, e.Message);
        }
    }

    /// <summary>Loads every page and its data once, so that XAML and Windows API errors fail CI.</summary>
    private async Task RunSmokeTestAsync(MainWindow window, INavigationService navigation)
    {
        foreach (var page in navigation.Pages)
        {
            navigation.NavigateTo(page.Id);
            await page.LoadAsync();
            window.UpdateLayout();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            _log?.LogInformation("Smoke test: {Page} loaded", page.Id);
        }
        _desktop!.Shutdown(0);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.LogCritical(e.Exception, "Unhandled exception");
        if (Program.SmokeTest)
        {
            Console.Error.WriteLine(e.Exception);
            Environment.Exit(1);
        }
        else if (_window is { IsLoaded: true })
        {
            _window.ShowError(e.Exception.Message);
            e.Handled = true;
        }
    }
}
