// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Windows;
using System.Windows.Threading;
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
    private bool _smokeTest;
    private TrayIcon? _tray;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // The elevated helper does one action and exits without opening anything.
        if (e.Args.FirstOrDefault() == DeviceControl.Argument)
        {
            Shutdown(DeviceControl.RunFromArguments(e.Args));
            return;
        }
        _smokeTest = e.Args.Contains("--smoke-test");
        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            _host = BuildHost();
            _log = _host.Services.GetRequiredService<ILogger<App>>();
            await _host.Services.GetRequiredService<Database>().MigrateAsync();
            var navigation = _host.Services.GetRequiredService<INavigationService>();

            var window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;
            _host.Services.GetRequiredService<WindowUserInterface>().Window = window;
            window.Show();
            _log.LogInformation("Started");

            var monitor = _host.Services.GetRequiredService<LiveMonitorViewModel>();
            _tray = new TrayIcon(window, () => monitor.MinimizeToTray);

            if (_smokeTest)
            {
                await RunSmokeTestAsync(window, navigation);
                return;
            }
            navigation.CurrentChanged += async (_, _) => await ActivateAsync(navigation.Current);
            // Lists of what is connected refresh themselves when a change is recorded.
            _host.Services.GetRequiredService<MonitorService>().Recorded += _ => Dispatcher.InvokeAsync(async () =>
            {
                if (navigation.Current.Id is PageId.Overview or PageId.Inventory or PageId.Topology)
                    await ActivateAsync(navigation.Current);
            });
            await monitor.RestoreAsync();
            await ActivateAsync(navigation.Current);
        }
        catch (Exception ex)
        {
            _log?.LogCritical(ex, "Start-up failed");
            Console.Error.WriteLine(ex);
            if (!_smokeTest) MessageBox.Show(ex.Message, "OpenUSB Studio could not start");
            Shutdown(1);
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
        services.AddSingleton(s => new AboutViewModel(version, data, s.GetRequiredService<IHistoryMaintenance>(),
            s.GetRequiredService<DeviceInventoryService>(), s.GetRequiredService<IUserInterface>()));
        services.AddSingleton<IDeviceControl, DeviceControl>();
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
            (MainWindow as MainWindow)?.Notify(Severity.Critical, page.Title, e.Message);
        }
    }

    /// <summary>Loads every page and its data once, so that XAML and Windows API errors fail CI.</summary>
    private async Task RunSmokeTestAsync(Window window, INavigationService navigation)
    {
        foreach (var page in navigation.Pages)
        {
            navigation.NavigateTo(page.Id);
            await page.LoadAsync();
            window.UpdateLayout();
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            _log?.LogInformation("Smoke test: {Page} loaded", page.Id);
        }
        Shutdown(0);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.LogCritical(e.Exception, "Unhandled exception");
        if (_smokeTest)
        {
            Console.Error.WriteLine(e.Exception);
            e.Handled = true;
            Shutdown(1);
        }
        else if (MainWindow is MainWindow { IsLoaded: true } window)
        {
            window.ShowError(e.Exception.Message);
            e.Handled = true;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _host?.Dispose();
        base.OnExit(e);
    }
}
