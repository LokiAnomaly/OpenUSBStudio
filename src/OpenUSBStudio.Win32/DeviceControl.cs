// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Win32.Native;

namespace OpenUSBStudio.Win32;

/// <summary>
/// Ejecting runs as the user. Enable, disable and uninstall need administrator rights, so this starts the same
/// program elevated for that one action and reads the result from its exit code.
/// </summary>
public sealed class DeviceControl : IDeviceControl, IDeviceRemover
{
    public const string Argument = "--device-action";
    public const string RemoveArgument = "--remove-disconnected";
    // Windows limits a command line to 32767 characters.
    private const int CommandLineBudget = 30000;
    private const int Cancelled = 1223, RebootRequired = 3010, Invalid = 87;
    private const uint DisableUiNotOk = 4, DisablePersist = 8;

    public static bool IsElevated =>
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public async Task<OperationResult> RunAsync(DeviceAction action, string instanceId)
    {
        if (action == DeviceAction.Eject || IsElevated) return await Task.Run(() => Execute(action, instanceId));
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            start.ArgumentList.Add(Argument);
            start.ArgumentList.Add(action.ToString());
            start.ArgumentList.Add(instanceId);
            using var process = Process.Start(start) ?? throw new Win32Exception(Cancelled);
            await process.WaitForExitAsync();
            return FromExitCode(process.ExitCode);
        }
        catch (Win32Exception e) { return new(e.NativeErrorCode, e.Message); }
    }

    /// <summary>One elevation for the whole list, or one per command line if it is very long.</summary>
    public async Task<OperationResult> RemoveAsync(IReadOnlyList<string> instanceIds)
    {
        if (IsElevated) return FromExitCode(await Task.Run(() => Remove(instanceIds)));
        var batches = new List<List<string>> { new() };
        var length = 0;
        foreach (var id in instanceIds)
        {
            if (length + id.Length + 3 > CommandLineBudget)
            {
                batches.Add([]);
                length = 0;
            }
            batches[^1].Add(id);
            length += id.Length + 3;
        }

        var outcome = new OperationResult(0, "Done.");
        foreach (var batch in batches)
        {
            try
            {
                var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
                start.ArgumentList.Add(RemoveArgument);
                foreach (var id in batch) start.ArgumentList.Add(id);
                using var process = Process.Start(start) ?? throw new Win32Exception(Cancelled);
                await process.WaitForExitAsync();
                var result = FromExitCode(process.ExitCode);
                if (!result.Success || result.NeedsRestart) outcome = result;
            }
            catch (Win32Exception e) { return new(e.NativeErrorCode, e.Message); }
        }
        return outcome;
    }

    /// <summary>
    /// The elevated side of the removal. It checks every ID itself: only USB and USBSTOR devices that are not
    /// present are uninstalled, whatever the command line says.
    /// </summary>
    public static int Remove(IEnumerable<string> instanceIds)
    {
        int failed = 0, restart = 0;
        foreach (var id in instanceIds)
        {
            if (!(id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)
                  || id.StartsWith("USBSTOR\\", StringComparison.OrdinalIgnoreCase))
                || id.Contains("ROOT_HUB", StringComparison.OrdinalIgnoreCase)
                || CfgMgr.CM_Locate_DevNodeW(out _, id, 0) == CfgMgr.Success // present
                || CfgMgr.CM_Locate_DevNodeW(out _, id, CfgMgr.LocatePhantom) != CfgMgr.Success) // already gone
                continue;
            var result = Uninstall(id);
            if (!result.Success && failed == 0) failed = result.Error;
            if (result.NeedsRestart) restart = RebootRequired;
        }
        return failed != 0 ? failed : restart;
    }

    /// <summary>The elevated side: runs the action named on the command line.</summary>
    public static int RunFromArguments(string[] args)
    {
        if (args.Length != 3 || !Enum.TryParse<DeviceAction>(args[1], out var action) || !Enum.IsDefined(action))
            return Invalid;
        var result = Execute(action, args[2]);
        return result.Success && result.NeedsRestart ? RebootRequired : result.Error;
    }

    private static OperationResult FromExitCode(int code) => code switch
    {
        0 => new(0, "Done."),
        RebootRequired => new(0, "Done. Restart the computer to finish.", true),
        _ => new(code, $"Error {code}: {new Win32Exception(code).Message}"),
    };

    private static OperationResult Execute(DeviceAction action, string instanceId)
    {
        // Uninstall also works on a device that is no longer present.
        var flags = action == DeviceAction.Uninstall ? CfgMgr.LocatePhantom : 0;
        var located = CfgMgr.CM_Locate_DevNodeW(out var node, instanceId, flags);
        if (located != CfgMgr.Success) return Failure(located);

        switch (action)
        {
            case DeviceAction.Enable:
                return Result(CfgMgr.CM_Enable_DevNode(node, 0));
            case DeviceAction.Disable:
                return Result(CfgMgr.CM_Disable_DevNode(node, DisableUiNotOk | DisablePersist));
            case DeviceAction.Eject:
                // A storage node is ejected through the USB device that carries it.
                while (CfgMgr.InstanceId(node)?.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) == false
                       && CfgMgr.CM_Get_Parent(out var parent, node, 0) == CfgMgr.Success)
                    node = parent;
                var veto = new StringBuilder(512);
                var result = CfgMgr.CM_Request_Device_EjectW(node, out var vetoType, veto, veto.Capacity, 0);
                if (result == CfgMgr.Success && vetoType == 0) return new(0, "It is now safe to remove the device.");
                var failure = Failure(result == CfgMgr.Success ? 0x17 : result);
                return failure with { Message = $"{failure.Message} Refused by: {veto} (veto type {vetoType})." };
            default:
                return Uninstall(instanceId);
        }
    }

    private static OperationResult Uninstall(string instanceId)
    {
        var set = SetupApi.SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero);
        if (set == SetupApi.Invalid) return LastError();
        try
        {
            var data = SpDevinfoData.Create();
            if (!SetupApi.SetupDiOpenDeviceInfoW(set, instanceId, IntPtr.Zero, 0, ref data)) return LastError();
            return SetupApi.DiUninstallDevice(IntPtr.Zero, set, ref data, 0, out var restart)
                ? new(0, restart ? "Done. Restart the computer to finish." : "Done.", restart)
                : LastError();
        }
        finally { SetupApi.SetupDiDestroyDeviceInfoList(set); }
    }

    private static OperationResult LastError()
    {
        var error = Marshal.GetLastWin32Error();
        return new(error, $"Error {error}: {new Win32Exception(error).Message}");
    }

    private static OperationResult Result(int cr) => cr == CfgMgr.Success ? new(0, "Done.") : Failure(cr);

    private static OperationResult Failure(int cr) =>
        new(CfgMgr.CM_MapCrToWin32Err(cr, 31), CfgMgr.Describe(cr));
}
