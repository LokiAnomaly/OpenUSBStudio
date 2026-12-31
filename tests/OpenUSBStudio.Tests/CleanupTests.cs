// SPDX-License-Identifier: GPL-3.0-or-later
using System.Net;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Services;
using OpenUSBStudio.UsbIds;
using Xunit;

namespace OpenUSBStudio.Tests;

public class CleanupTests
{
    private const string Plugged = @"USB\VID_1&PID_2\A", Unplugged = @"USB\VID_1&PID_2\B";

    private sealed class Remover(FakeDevices devices, int error) : IDeviceRemover
    {
        public List<string> Asked { get; } = [];
        public Task<OperationResult> RemoveAsync(IReadOnlyList<string> instanceIds)
        {
            Asked.AddRange(instanceIds);
            if (error == 0) devices.Items.RemoveAll(o => instanceIds.Contains(o.Identity.InstanceId));
            return Task.FromResult(new OperationResult(error, "result"));
        }
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1223, 0, 2)] // the administrator prompt was declined
    public async Task Only_disconnected_devices_are_removed(int error, int removed, int left)
    {
        var devices = new FakeDevices();
        devices.Items.Add(FakeDevices.Observation(Plugged, true));
        devices.Items.Add(FakeDevices.Observation(Unplugged, false));
        var observations = new FakeObservations();
        var inventory = new DeviceInventoryService(devices, observations, new FakeCorrelations(),
            UsbIdDatabase.Parse(new StringReader("")));
        var remover = new Remover(devices, error);
        var candidates = DeviceCleanupService.Candidates(await inventory.RefreshAsync());

        var result = await new DeviceCleanupService(remover, devices, observations, inventory).RunAsync(candidates);

        Assert.Equal(new[] { Unplugged }, remover.Asked);
        Assert.Equal(removed, result.Removed);
        Assert.Equal(left, (await observations.GetDevicesAsync()).Count);
    }

    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }

    private static Task<UpdateCheck> Check(HttpStatusCode status, string tag, string url = UpdateService.ReleasesPage + "/tag/x") =>
        new UpdateService(new HttpClient(new Answer(status, $$"""{"tag_name":"{{tag}}","html_url":"{{url}}"}""")), "1.0.0")
            .CheckAsync();

    [Theory]
    [InlineData("v1.0.1", "1.0.1")]
    [InlineData("v1.10", "1.10.0")]
    [InlineData("v1.0.0", null)]
    [InlineData("0.9.0", null)]
    [InlineData("nightly", null)]
    public async Task Only_a_newer_release_is_offered(string tag, string? expected) =>
        Assert.Equal(expected, (await Check(HttpStatusCode.OK, tag)).NewVersion);

    [Fact]
    public async Task Foreign_addresses_are_not_opened_and_no_release_is_not_an_error()
    {
        Assert.Equal(UpdateService.ReleasesPage, (await Check(HttpStatusCode.OK, "v2.0.0", "https://example.com/x")).Url);
        Assert.StartsWith("No release", (await Check(HttpStatusCode.NotFound, "")).Message);
    }
}
