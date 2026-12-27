// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using OpenUSBStudio.Core.Evidence;

namespace OpenUSBStudio.Win32.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct DevPropKey(Guid fmtid, uint pid)
{
    public Guid Fmtid = fmtid;
    public uint Pid = pid;
}

internal static class CfgMgr
{
    public const int Success = 0, NoSuchDevNode = 0x0D, BufferSmall = 0x1A, NoSuchValue = 0x25, AccessDenied = 0x33;
    public const uint LocatePhantom = 1;

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Locate_DevNodeW(out uint devInst, string instanceId, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Get_Device_IDW(uint devInst, [Out] char[] buffer, int length, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Get_DevNode_PropertyW(uint devInst, in DevPropKey key, out uint type,
        [Out] byte[]? buffer, ref uint size, uint flags);

    [DllImport("cfgmgr32.dll")]
    public static extern int CM_Get_Parent(out uint parent, uint devInst, uint flags);

    [DllImport("cfgmgr32.dll")]
    public static extern int CM_Disable_DevNode(uint devInst, uint flags);

    [DllImport("cfgmgr32.dll")]
    public static extern int CM_Enable_DevNode(uint devInst, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Request_Device_EjectW(uint devInst, out int vetoType, StringBuilder vetoName,
        int length, uint flags);

    [DllImport("cfgmgr32.dll")]
    public static extern int CM_MapCrToWin32Err(int cr, int defaultError);

    public static string Describe(int cr) =>
        $"CONFIGRET 0x{cr:X2}: {new Win32Exception(CM_MapCrToWin32Err(cr, 31)).Message}";

    public static string? InstanceId(uint devInst)
    {
        var buffer = new char[512];
        return CM_Get_Device_IDW(devInst, buffer, buffer.Length, 0) == Success
            ? new string(buffer, 0, Math.Max(0, Array.IndexOf(buffer, '\0')))
            : null;
    }

    /// <summary>One device property as text, with the reason when it cannot be read.</summary>
    public static PropertyEvidence Property(uint devInst, string name, in DevPropKey key, string keyName)
    {
        var source = $"CM_Get_DevNode_PropertyW({keyName})";
        uint size = 0;
        var result = CM_Get_DevNode_PropertyW(devInst, key, out var type, null, ref size, 0);
        byte[] data = [];
        if (result == BufferSmall)
        {
            data = new byte[size];
            result = CM_Get_DevNode_PropertyW(devInst, key, out type, data, ref size, 0);
        }
        if (result != Success)
            return new PropertyEvidence(name, null, source, Status: result switch
            {
                NoSuchValue => ReadStatus.NotPresent,
                AccessDenied => ReadStatus.AccessDenied,
                _ => ReadStatus.Failed,
            }, ErrorCode: result);

        var value = Format(type, data.AsSpan(0, (int)size));
        return new PropertyEvidence(name, value, source,
            Status: value is null ? ReadStatus.NotPresent : ReadStatus.Ok);
    }

    private static string? Format(uint type, ReadOnlySpan<byte> data)
    {
        switch (type)
        {
            case 0x12: // string
                return Encoding.Unicode.GetString(data).TrimEnd('\0') is { Length: > 0 } s ? s : null;
            case 0x2012: // string list, joined by newlines
                return Encoding.Unicode.GetString(data).Split('\0', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } list
                    ? string.Join('\n', list) : null;
            case 0x0D when data.Length >= 16:
                return new Guid(data[..16]).ToString("B");
            case 0x07 or 0x06 when data.Length >= 4:
                return BitConverter.ToUInt32(data).ToString(System.Globalization.CultureInfo.InvariantCulture);
            case 0x10 when data.Length >= 8:
                var ticks = BitConverter.ToInt64(data);
                return ticks > 0 ? DateTimeOffset.FromFileTime(ticks).ToUniversalTime().ToString("O") : null;
            case 0x11 when data.Length >= 1:
                return data[0] != 0 ? "True" : "False";
            default:
                return Convert.ToHexString(data);
        }
    }
}
