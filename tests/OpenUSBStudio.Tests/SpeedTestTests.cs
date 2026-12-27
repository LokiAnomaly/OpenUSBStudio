// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Services;
using Xunit;

namespace OpenUSBStudio.Tests;

public sealed class SpeedTestTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ousb").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Measures_and_leaves_no_file()
    {
        var result = await new SpeedTestService().RunAsync(_folder, 2 << 20);
        Assert.Equal(2L << 20, result.Bytes);
        Assert.True(result.WriteMegabytesPerSecond > 0 && result.ReadMegabytesPerSecond > 0);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    private sealed class CancelAfterFirstBlock(CancellationTokenSource source) : IProgress<double>
    {
        public void Report(double value) => source.Cancel();
    }

    [Fact]
    public async Task Cancelling_removes_the_file()
    {
        using var cancel = new CancellationTokenSource();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new SpeedTestService().RunAsync(_folder, 4 << 20, new CancelAfterFirstBlock(cancel), cancel.Token));
        Assert.Empty(Directory.GetFiles(_folder));
    }
}
