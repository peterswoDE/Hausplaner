using System.Security.Cryptography;
using System.Text.Json;

namespace Hausplaner.Core.Updates;

/// <summary>
/// Description of the newest release (docs/07-release.md → Auto-Update), published next to the installer as
/// <c>latest.json</c>: <c>{ "version": "0.2.0", "url": "https://…/Hausplaner-Setup-0.2.0.exe", "sha256": "…", "notes": "…" }</c>.
/// </summary>
public sealed record UpdateManifest(Version Version, Uri InstallerUrl, string Sha256, string Notes)
{
    /// <summary>Parses a manifest; returns null for anything malformed (an update check must never crash the app).</summary>
    public static UpdateManifest? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var version = ParseVersion(root.TryGetProperty("version", out var v) ? v.GetString() : null);
            var url = root.TryGetProperty("url", out var u) ? u.GetString() : null;
            var sha = root.TryGetProperty("sha256", out var s) ? s.GetString() : null;
            var notes = root.TryGetProperty("notes", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "";
            if (version is null || sha is null || !IsSha256(sha)) return null;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return null;
            return new UpdateManifest(version, uri, sha.ToLowerInvariant(), notes);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null; // a property of the wrong type
        }
    }

    /// <summary>"0.2.0", "v0.2", "1.0.3.4" → Version; null if not a version.</summary>
    public static Version? ParseVersion(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().TrimStart('v', 'V');
        if (!Version.TryParse(t.Contains('.') ? t : t + ".0", out var version)) return null;
        // Normalise missing parts to 0, so 0.2 == 0.2.0.
        return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
    }

    public bool IsNewerThan(Version installed) => Version > Normalize(installed);

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));

    /// <summary>True if the downloaded installer has the published hash.</summary>
    public bool Matches(ReadOnlySpan<byte> installer) =>
        Convert.ToHexString(SHA256.HashData(installer)).Equals(Sha256, StringComparison.OrdinalIgnoreCase);

    private static bool IsSha256(string s) => s.Length == 64 && s.All(Uri.IsHexDigit);
}
