// SPDX-License-Identifier: GPL-3.0-or-later
using System.Net;
using System.Text.Json;

namespace OpenUSBStudio.Services;

/// <param name="Url">The release page, when a newer version exists.</param>
public sealed record UpdateCheck(string Message, string? NewVersion = null, string? Url = null);

/// <summary>Asks GitHub for the latest published release. Nothing is downloaded or installed.</summary>
public sealed class UpdateService(HttpClient client, string currentVersion)
{
    public const string ReleasesPage = "https://github.com/LokiAnomaly/OpenUSBStudio/releases";
    private const string Latest = "https://api.github.com/repos/LokiAnomaly/OpenUSBStudio/releases/latest";

    public async Task<UpdateCheck> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Latest);
            // GitHub refuses requests without a user agent.
            request.Headers.UserAgent.ParseAdd("OpenUSBStudio/" + currentVersion);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound) return new("No release has been published yet.");
            if (!response.IsSuccessStatusCode)
                return new($"Could not check: GitHub answered {(int)response.StatusCode}.");

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            var tag = json.RootElement.GetProperty("tag_name").GetString() ?? "";
            var url = json.RootElement.GetProperty("html_url").GetString() ?? "";
            if (Parse(tag) is not { } latest || Parse(currentVersion) is not { } current)
                return new($"Could not compare versions: the latest release is tagged \"{tag}\".");
            if (latest <= current) return new($"Version {currentVersion} is up to date.");
            // The address is opened by the shell, so only this project's release pages are accepted.
            if (!url.StartsWith(ReleasesPage + "/", StringComparison.OrdinalIgnoreCase)) url = ReleasesPage;
            var version = latest.ToString(3);
            return new($"Version {version} is available.", version, url);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new("Could not check: GitHub did not answer in time.");
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException
                                      or InvalidOperationException)
        {
            return new("Could not check: " + e.Message);
        }
    }

    /// <summary>Reads "v1.2", "1.2.3" or "v1.2.3-rc1" as three numbers. Null for anything else.</summary>
    public static Version? Parse(string tag)
    {
        var text = tag.Trim().TrimStart('v', 'V').Split('-', '+')[0];
        return Version.TryParse(text, out var v) ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) : null;
    }
}
