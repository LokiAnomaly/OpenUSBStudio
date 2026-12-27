// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace OpenUSBStudio.Services;

public sealed record SpeedResult(long Bytes, double WriteMegabytesPerSecond, double ReadMegabytesPerSecond,
    DateTimeOffset FinishedUtc);

/// <summary>Sequential write and read of a temporary file, bypassing the Windows file cache. Nothing leaves the computer.</summary>
public sealed class SpeedTestService
{
    public const string FilePrefix = "openusbstudio-speedtest-";
    private const int Block = 1 << 20, Alignment = 4096;
    private const long Margin = 16L << 20;
    private const FileOptions NoBuffering = (FileOptions)0x20000000; // FILE_FLAG_NO_BUFFERING

    public Task<SpeedResult> RunAsync(string folder, long bytes, IProgress<double>? progress = null,
        CancellationToken ct = default) => Task.Run(() => Run(folder, bytes, progress, ct), ct);

    private static SpeedResult Run(string folder, long bytes, IProgress<double>? progress, CancellationToken ct)
    {
        if (bytes < Block) throw new ArgumentOutOfRangeException(nameof(bytes), "The test needs at least 1 MiB.");
        var blocks = bytes / Block;
        bytes = blocks * Block;
        var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace;
        if (free < bytes + Margin)
            throw new IOException($"Not enough free space: {bytes >> 20} MiB needed plus {Margin >> 20} MiB spare.");

        // Unbuffered I/O needs a sector-aligned buffer.
        var raw = GC.AllocateArray<byte>(Block + Alignment, pinned: true);
        var address = (long)Marshal.UnsafeAddrOfPinnedArrayElement(raw, 0);
        var buffer = raw.AsMemory((int)((Alignment - address % Alignment) % Alignment), Block);
        RandomNumberGenerator.Fill(buffer.Span); // incompressible

        var path = Path.Combine(folder, $"{FilePrefix}{Guid.NewGuid():N}.tmp");
        var created = false;
        try
        {
            double write, read;
            var clock = new Stopwatch();
            using (var file = File.OpenHandle(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                       NoBuffering | FileOptions.WriteThrough))
            {
                created = true;
                clock.Start();
                for (long i = 0; i < blocks; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    RandomAccess.Write(file, buffer.Span, i * Block);
                    progress?.Report((i + 1) / (2.0 * blocks));
                }
                RandomAccess.FlushToDisk(file);
                write = bytes / 1e6 / clock.Elapsed.TotalSeconds;
            }
            using (var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, NoBuffering))
            {
                clock.Restart();
                for (long i = 0; i < blocks; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    if (RandomAccess.Read(file, buffer.Span, i * Block) != Block)
                        throw new IOException("The test file is shorter than what was written.");
                    progress?.Report(0.5 + (i + 1) / (2.0 * blocks));
                }
                read = bytes / 1e6 / clock.Elapsed.TotalSeconds;
            }
            return new(bytes, write, read, DateTimeOffset.UtcNow);
        }
        finally
        {
            // If the drive was pulled out there is nothing to delete, and that error must not hide the first one.
            if (created)
                try { File.Delete(path); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.TraceWarning(e.Message); }
        }
    }
}
