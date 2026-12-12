using System;
using Newtonsoft.Json.Linq;

namespace Pulsar.Shared.Network;

public static class GitHub
{
    // Optional GitHub PAT to lift the anonymous rate limit
    public static string Token { get; set; } =
        Environment.GetEnvironmentVariable("PULSAR_GITHUB_TOKEN");

    internal static bool IsTokenHost(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps && uri.Host is "api.github.com" or "codeload.github.com";

    private const string ReleaseInfo = "https://api.github.com/repos/{0}/releases";

    public static bool GetReleaseVersion(string repo, out Version version, bool beta = false)
    {
        version = null;
        LogFile.WriteLine("Checking version of " + repo);

        try
        {
            string text = GetText(string.Format(ReleaseInfo, repo));
            foreach (JToken item in JArray.Parse(text))
            {
                if (!beta && (bool)item["prerelease"])
                    continue;

                string strVersion = item["tag_name"].ToString().TrimStart('v');
                version = new Version(strVersion);

                return true;
            }
        }
        catch (Exception e)
        {
            LogFile.Error("Error while fetching version: " + e);
            return false;
        }

        LogFile.Error("Could not find version in JSON! ");
        return false;
    }

    public static JObject GetReleaseJson(string repo, string tag)
    {
        string url = string.Format(ReleaseInfo, repo) + "/tags/" + tag;
        return JObject.Parse(GetText(url));
    }

    private static string GetText(string url)
    {
        Uri uri = new(url, UriKind.Absolute);
        return NetworkClient.GetStringAsync(uri).GetAwaiter().GetResult();
    }
}
