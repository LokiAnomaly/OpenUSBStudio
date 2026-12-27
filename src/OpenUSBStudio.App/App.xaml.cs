// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop;

public partial class App : Application
{
    private IHost? _host;
    private ILogger<App>? _log;
    private bool _smokeTest;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _smokeTest = e.Args.Contains("--smoke-test");
        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            _host = BuildHost();
            _log = _host.Services.GetRequiredService<ILogger<App>>();
            var navigation = _host.Services.GetRequiredService<INavigationService>();
            navigation.CurrentChanged += (_, _) => _log.LogInformation("Page: {Page}", navigation.Current.Id);

            var window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();
            _log.LogInformation("Started");

            if (_smokeTest) RunSmokeTest(window, navigation);
        }
        catch (Exception ex) when (_smokeTest)
        {
            _log?.LogCritical(ex, "Smoke test failed");
            Console.Error.WriteLine(ex);
            Shutdown(1);
        }
    }

    private static IHost BuildHost()
    {
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "unknown";
        var logFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenUSBStudio", "logs");

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddDebug();
        builder.Logging.AddProvider(new FileLoggerProvider(logFolder));
        builder.Services.AddSingleton<INavigationService>(_ => new NavigationService(ModuleCatalog.Create(version)));
        builder.Services.AddSingleton<ShellViewModel>();
        builder.Services.AddSingleton<MainWindow>();
        return builder.Build();
    }

    /// <summary>Loads every page once, so that XAML errors fail the build in CI.</summary>
    private void RunSmokeTest(Window window, INavigationService navigation) =>
        Dispatcher.InvokeAsync(() =>
        {
            foreach (var page in navigation.Pages)
            {
                navigation.NavigateTo(page.Id);
                window.UpdateLayout();
            }
            Shutdown(0);
        }, DispatcherPriority.ApplicationIdle);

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
        _host?.Dispose();
        base.OnExit(e);
    }
}
