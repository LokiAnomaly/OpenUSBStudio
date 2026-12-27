// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Core.Usb;

namespace OpenUSBStudio.Services;

public sealed class TopologyService(ITopologySource source)
{
    public IReadOnlyList<TopologyNode> Current { get; private set; } = [];

    public async Task<IReadOnlyList<TopologyNode>> RefreshAsync(CancellationToken ct = default) =>
        Current = TopologyBuilder.Build(await Task.Run(() => source.Read(ct), ct).ConfigureAwait(false));

    public TopologyNode? Find(string instanceId) => Current.SelectMany(TopologyBuilder.Flatten)
        .FirstOrDefault(n => string.Equals(n.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase));
}
