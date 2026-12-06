using System.Text.RegularExpressions;

namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>Reads a device and a browser name out of a User-Agent for the sessions list (best effort, no library).</summary>
internal static partial class UserAgentParser
{
    public static (string Device, string Browser) Parse(string? userAgent)
    {
        var agent = userAgent ?? string.Empty;
        return (Device(agent), Browser(agent));
    }

    private static string Device(string agent)
    {
        if (AndroidVersion().Match(agent) is { Success: true } android)
        {
            return $"Android {android.Groups[1].Value}";
        }

        if (agent.Contains("iPhone", StringComparison.Ordinal))
        {
            return "iPhone";
        }

        if (agent.Contains("iPad", StringComparison.Ordinal))
        {
            return "iPad";
        }

        if (agent.Contains("Windows", StringComparison.Ordinal))
        {
            return "Windows";
        }

        if (agent.Contains("Mac OS X", StringComparison.Ordinal) || agent.Contains("Macintosh", StringComparison.Ordinal))
        {
            return "macOS";
        }

        if (agent.Contains("Linux", StringComparison.Ordinal))
        {
            return "Linux";
        }

        return "Unknown";
    }

    private static string Browser(string agent)
    {
        // Order matters: Edge and Opera also say Chrome, Chrome also says Safari.
        foreach (var (token, name) in new[] { ("Edg/", "Edge"), ("OPR/", "Opera"), ("Firefox/", "Firefox"), ("Chrome/", "Chrome"), ("Version/", "Safari") })
        {
            var at = agent.IndexOf(token, StringComparison.Ordinal);
            if (at < 0)
            {
                continue;
            }

            var major = Major().Match(agent[(at + token.Length)..]);
            return major.Success ? $"{name} {major.Value}" : name;
        }

        return "Unknown";
    }

    [GeneratedRegex(@"Android (\d+)")]
    private static partial Regex AndroidVersion();

    [GeneratedRegex(@"^\d+")]
    private static partial Regex Major();
}
