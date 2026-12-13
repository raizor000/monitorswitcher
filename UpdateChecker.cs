using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace MonitorSwitcher;

internal sealed record UpdateCheckResult(bool HasUpdate, string CurrentVersion, string LatestVersion, string ReleaseUrl);

internal static class UpdateChecker
{
    private const string LatestReleaseApi = "https://api.github.com/repos/raizor000/monitorswitcher/releases/latest";

    public static string CurrentVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
        }
    }

    public static async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MonitorSwitcher", CurrentVersion));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var resp = await client.GetAsync(LatestReleaseApi, ct);
        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        string tag = root.TryGetProperty("tag_name", out var tagEl) ? (tagEl.GetString() ?? "") : "";
        string url = root.TryGetProperty("html_url", out var urlEl) ? (urlEl.GetString() ?? "") : "";

        string normalizedLatest = tag.TrimStart('v', 'V').Split('-')[0];
        bool hasUpdate = Version.TryParse(normalizedLatest, out var latestVer)
                         && Version.TryParse(CurrentVersion, out var curVer)
                         && latestVer > curVer;

        return new UpdateCheckResult(hasUpdate, CurrentVersion, string.IsNullOrEmpty(normalizedLatest) ? tag : normalizedLatest, url);
    }
}
