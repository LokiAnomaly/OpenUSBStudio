// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows.Input;
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Services;

namespace OpenUSBStudio.Presentation;

/// <summary>The update section of the About page.</summary>
public sealed class UpdateViewModel : ViewModelBase
{
    private const string OnStart = "update.onStart";
    private readonly UpdateService _updates;
    private readonly ISettingsRepository _settings;
    private readonly IUserInterface _ui;
    private bool _checkOnStart;

    public UpdateViewModel(UpdateService updates, ISettingsRepository settings, IUserInterface ui)
    {
        (_updates, _settings, _ui) = (updates, settings, ui);
        CheckCommand = new AsyncCommand(CheckAsync, e => ui.Notify(Severity.Caution, "Updates", e.Message));
    }

    public ICommand CheckCommand { get; }
    public string Status { get; private set; } = "Not checked yet. Checking contacts github.com.";
    public string? ReleaseUrl { get; private set; }
    public bool IsAvailable => ReleaseUrl != null;

    public bool CheckOnStart
    {
        get => _checkOnStart;
        set { _checkOnStart = value; Raise(); Save(value); }
    }

    /// <summary>Called once at start. Speaks up only when there is a newer version.</summary>
    public async Task RestoreAsync()
    {
        _checkOnStart = await _settings.GetAsync(OnStart) == bool.TrueString;
        Raise(nameof(CheckOnStart));
        if (!_checkOnStart) return;
        await CheckAsync();
        if (IsAvailable) _ui.Notify(Severity.Success, "Update available", Status + " Open the About page to get it.");
    }

    public async Task CheckAsync()
    {
        Set("Checking…", null);
        var result = await _updates.CheckAsync();
        Set(result.Message, result.Url);
    }

    private void Set(string status, string? url)
    {
        (Status, ReleaseUrl) = (status, url);
        Raise(nameof(Status));
        Raise(nameof(ReleaseUrl));
        Raise(nameof(IsAvailable));
    }

    private async void Save(bool value)
    {
        try { await _settings.SetAsync(OnStart, value.ToString()); }
        catch (Exception e) { _ui.Notify(Severity.Caution, "Updates", "Setting not saved: " + e.Message); }
    }
}
