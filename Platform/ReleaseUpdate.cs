using System.Text.Json;
using System.Text.RegularExpressions;

namespace Craft;

public sealed record ReleaseUpdate(string Tag, Uri Download, string Digest)
{
    // Release tags follow vMAJOR.MINOR.PATCH, optionally with prerelease identifiers.
    private static readonly Regex TagPattern = new(@"^v?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z.-]+)?$");

    private static int CompareNumber(string a, string b) =>
        a.Length == b.Length ? string.CompareOrdinal(a, b) : a.Length.CompareTo(b.Length);

    private static int Compare(Match a, Match b)
    {
        for (int i = 1; i <= 3; i++)
        {
            int diff = CompareNumber(a.Groups[i].Value, b.Groups[i].Value);
            if (diff != 0) return diff;
        }
        var left = a.Groups[4];
        var right = b.Groups[4];
        if (left.Success != right.Success) return left.Success ? -1 : 1;
        var x = left.Value.Split('.');
        var y = right.Value.Split('.');
        for (int i = 0; i < Math.Min(x.Length, y.Length); i++)
        {
            bool xn = x[i].All(char.IsAsciiDigit), yn = y[i].All(char.IsAsciiDigit);
            int diff = xn && yn ? CompareNumber(x[i], y[i]) :
                xn != yn ? (xn ? -1 : 1) : string.CompareOrdinal(x[i], y[i]);
            if (diff != 0) return diff;
        }
        return x.Length.CompareTo(y.Length);
    }

    public static ReleaseUpdate? Find(JsonElement releases, string installed)
    {
        var best = TagPattern.Match(installed);
        if (!best.Success) throw new FormatException("无法识别当前版本 " + installed);
        ReleaseUpdate? update = null;
        foreach (var release in releases.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean()) continue;
            var tag = release.GetProperty("tag_name").GetString()!;
            var candidate = TagPattern.Match(tag);
            if (!candidate.Success || Compare(candidate, best) <= 0) continue;
            const string name = "WinAppCraftSetup.exe";
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != name) continue;
                var url = new Uri($"https://github.com/walkskysu/winapp-craft/releases/download/{Uri.EscapeDataString(tag)}/{name}");
                var digest = asset.TryGetProperty("digest", out var hash) ? hash.GetString() : null;
                if (digest == null || !Regex.IsMatch(digest, "^sha256:[0-9a-fA-F]{64}$"))
                    throw new FormatException("安装包缺少 SHA-256 校验值。");
                update = new(tag, url, digest.Substring(7));
                best = candidate;
            }
        }
        return update;
    }
}
