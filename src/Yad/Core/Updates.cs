using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Yad.Core;

/// <summary>A published Yed version.</summary>
public sealed class ReleaseInfo
{
    public string Version { get; set; } = "";
    public string Notes { get; set; } = "";
    public string PageUrl { get; set; } = "";
    /// <summary>The setup file, or null when the release has none.</summary>
    public string? SetupUrl { get; set; }

    [JsonIgnore] public bool IsNewer => Updates.Parse(Version) is { } v && v > Updates.Current;
}

/// <summary>Looks for newer releases on GitHub. It only reports them: downloads open in the browser and nothing installs by itself.</summary>
public static class Updates
{
    private const string Home = "https://github.com/Yllkr/Yed/releases/";
    private const string Api = "https://api.github.com/repos/Yllkr/Yed/releases?per_page=30";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 4_000_000 };

    public static Version Current
    {
        get { var v = typeof(Updates).Assembly.GetName().Version ?? new Version(0, 0, 0); return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
    }

    /// <summary>The newest published version. Throws when GitHub can't be reached.</summary>
    public static async Task<ReleaseInfo?> FetchLatestAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Api);
        request.Headers.UserAgent.ParseAdd("Yed");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return Latest(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
    }

    /// <summary>Picks the highest vX.Y.Z that isn't a draft. Pre-releases count, which GitHub's own "latest" skips.</summary>
    public static ReleaseInfo? Latest(string json)
    {
        using var doc = JsonDocument.Parse(json);
        ReleaseInfo? best = null;
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.GetProperty("draft").GetBoolean() || Parse(r.GetProperty("tag_name").GetString()) is not { } v) continue;
            if (best != null && v <= Parse(best.Version)) continue;
            string? setup = r.GetProperty("assets").EnumerateArray()
                .Where(a => a.GetProperty("name").GetString() is { } n && n.StartsWith("Yed-Setup-") && n.EndsWith(".exe"))
                .Select(a => a.GetProperty("browser_download_url").GetString()).FirstOrDefault(IsOurs);
            string? page = r.GetProperty("html_url").GetString();
            best = new ReleaseInfo { Version = v.ToString(3), Notes = Plain(r.GetProperty("body").GetString()), PageUrl = IsOurs(page) ? page! : Home, SetupUrl = setup };
        }
        return best;
    }

    public static Version? Parse(string? tag)
    {
        string[] parts = (tag ?? "").TrimStart('v', 'V').Split('.');
        return parts.Length == 3 && parts.All(p => p.Length is > 0 and < 6 && p.All(char.IsAsciiDigit)) ? new Version(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2])) : null;
    }

    public static bool IsOurs(string? url) => url != null && url.StartsWith(Home, StringComparison.Ordinal);

    /// <summary>Release notes without the markdown marks, short enough for a card.</summary>
    private static string Plain(string? body)
    {
        var lines = (body ?? "").Replace("\r", "").Split('\n').Select(l => l.TrimStart('#').Replace("**", "").Replace("`", "").TrimEnd())
            .Select(l => l.StartsWith("- ") || l.StartsWith("* ") ? "• " + l[2..] : l.TrimStart());
        string text = string.Join('\n', lines).Trim();
        while (text.Contains("\n\n\n")) text = text.Replace("\n\n\n", "\n\n");
        return text.Length > 4000 ? text[..4000] + "…" : text;
    }
}
