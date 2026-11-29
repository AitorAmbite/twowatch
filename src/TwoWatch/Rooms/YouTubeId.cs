using System.Text.RegularExpressions;

namespace TwoWatch.Rooms;

public static partial class YouTubeId
{
    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex IdRegex();

    public static bool IsValid(string? id) => id is not null && IdRegex().IsMatch(id);

    /// <summary>Extrae el ID de enlaces youtube.com / youtu.be. Devuelve null si no es válido.</summary>
    public static string? Parse(string? input)
    {
        if (input is null || input.Length > 300 || !Uri.TryCreate(input.Trim(), UriKind.Absolute, out var u)) return null;
        if (u.Scheme is not ("http" or "https")) return null;
        string? id = null;
        var host = u.Host.ToLowerInvariant();
        if (host == "youtu.be") id = u.AbsolutePath.Trim('/');
        else if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com")
        {
            var parts = u.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (u.AbsolutePath == "/watch") id = System.Web.HttpUtility.ParseQueryString(u.Query)["v"];
            else if (parts.Length == 2 && parts[0] is "shorts" or "embed") id = parts[1];
        }
        return IsValid(id) ? id : null;
    }
}
