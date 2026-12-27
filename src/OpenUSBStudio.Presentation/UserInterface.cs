// SPDX-License-Identifier: GPL-3.0-or-later
namespace OpenUSBStudio.Presentation;

/// <summary>What view models need from the window.</summary>
public interface IUserInterface
{
    Task<bool> ConfirmAsync(string title, string message, string acknowledgement, string action);
    string? PickSaveFile(string suggestedName, string filter);
    string? PickOpenFile(string filter);
    void Notify(Severity severity, string title, string message);
    void Copy(string text);
    /// <summary>Runs on the UI thread. Used for events that arrive on other threads.</summary>
    void Post(Action action);
}
