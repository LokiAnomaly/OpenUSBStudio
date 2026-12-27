// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using OpenUSBStudio.Core.Platform;

namespace OpenUSBStudio.Win32;

/// <summary>A thin, read-only wrapper over wevtapi.</summary>
public sealed class EventLogReader : IEventLogReader
{
    private const int QueryChannelPath = 1, QueryFilePath = 2, QueryReverse = 0x200, RenderEventXml = 1;
    private const int InsufficientBuffer = 122, NoMoreItems = 259, AccessDeniedError = 5, ChannelNotFound = 15007;

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr EvtQuery(IntPtr session, string path, string query, int flags);

    [DllImport("wevtapi.dll", SetLastError = true)]
    private static extern bool EvtNext(IntPtr results, int size, [Out] IntPtr[] events, int timeout, int flags,
        out int returned);

    [DllImport("wevtapi.dll", SetLastError = true)]
    private static extern bool EvtRender(IntPtr context, IntPtr fragment, int flags, int size, IntPtr buffer,
        out int used, out int count);

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr EvtOpenChannelConfig(IntPtr session, string channel, int flags);

    [DllImport("wevtapi.dll", SetLastError = true)]
    private static extern bool EvtGetChannelConfigProperty(IntPtr config, int id, int flags, int size, IntPtr buffer,
        out int used);

    [DllImport("wevtapi.dll")]
    private static extern bool EvtClose(IntPtr handle);

    public ChannelStatus Check(string channel)
    {
        var config = EvtOpenChannelConfig(IntPtr.Zero, channel, 0);
        if (config == IntPtr.Zero) return Failure(Marshal.GetLastWin32Error());
        var buffer = Marshal.AllocHGlobal(64);
        try
        {
            // Property 0 is EvtChannelConfigEnabled, a BOOL in an EVT_VARIANT.
            if (!EvtGetChannelConfigProperty(config, 0, 0, 64, buffer, out _))
                return Failure(Marshal.GetLastWin32Error());
            return new(Marshal.ReadInt32(buffer) != 0 ? ChannelState.Available : ChannelState.Disabled);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            EvtClose(config);
        }
    }

    public IEnumerable<string> Query(string source, bool isFile, string xpath, int limit, CancellationToken ct)
    {
        var results = EvtQuery(IntPtr.Zero, source, xpath,
            (isFile ? QueryFilePath : QueryChannelPath) | QueryReverse);
        if (results == IntPtr.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            if (error == AccessDeniedError) throw new UnauthorizedAccessException(new Win32Exception(error).Message);
            throw new Win32Exception(error);
        }
        try
        {
            var events = new IntPtr[1];
            for (var i = 0; i < limit; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (!EvtNext(results, 1, events, 5000, 0, out _))
                {
                    var error = Marshal.GetLastWin32Error();
                    if (error == NoMoreItems) yield break;
                    throw new Win32Exception(error);
                }
                string xml;
                try { xml = Render(events[0]); }
                finally { EvtClose(events[0]); }
                yield return xml;
            }
        }
        finally { EvtClose(results); }
    }

    private static string Render(IntPtr item)
    {
        EvtRender(IntPtr.Zero, item, RenderEventXml, 0, IntPtr.Zero, out var size, out _);
        var error = Marshal.GetLastWin32Error();
        if (error != InsufficientBuffer) throw new Win32Exception(error);
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (!EvtRender(IntPtr.Zero, item, RenderEventXml, size, buffer, out _, out _)) throw new Win32Exception();
            return Marshal.PtrToStringUni(buffer)!;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private static ChannelStatus Failure(int error) => new(error switch
    {
        AccessDeniedError => ChannelState.AccessDenied,
        ChannelNotFound => ChannelState.NotFound,
        _ => ChannelState.Failed,
    }, new Win32Exception(error).Message);
}
