// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using Avalonia;
using OpenUSBStudio.Win32;

namespace OpenUSBStudio.Desktop;

public static class Program
{
    public static bool SmokeTest { get; private set; }

    [STAThread]
    private static int Main(string[] args)
    {
        // The elevated helper does one job and exits without opening anything.
        if (args.FirstOrDefault() == DeviceControl.Argument) return DeviceControl.RunFromArguments(args);
        if (args.FirstOrDefault() == DeviceControl.RemoveArgument) return DeviceControl.Remove(args.Skip(1));
        if (args is [StorageLogCleaner.Argument]) return StorageLogCleaner.Clear();
        SmokeTest = args.Contains("--smoke-test");
        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            if (!SmokeTest) _ = MessageBox(IntPtr.Zero, e.Message, "OpenUSB Studio could not start", 0x10);
            return 1;
        }
    }

    // Also used by the designer.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr window, string text, string caption, int type);
}
