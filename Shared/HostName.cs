using System;
using System.IO;

namespace Pulsar.Shared;

public static class HostName
{
    // Some PRETTY_NAMEs carry the release and edition, too long for a button.
    private const int MaxLength = 24;

    // Inside Steam's container or Flatpak, /etc describes the container and /run/host the host.
    private static readonly string[] osReleaseFiles =
    [
        "/run/host/os-release",
        "/run/host/etc/os-release",
        "/etc/os-release",
    ];

    private static string linuxName;

    // Replacing just the word keeps the translation, and any name another plugin already put there.
    public static string GetExitText(string gameText, string windowsText)
    {
        if (Tools.IsWindows() && !Tools.IsWine())
            return windowsText;

        linuxName ??= ReadLinuxName(
            Tools.IsWine() ? Array.ConvertAll(osReleaseFiles, x => "Z:" + x) : osReleaseFiles
        );
        return gameText?.Replace("Windows", linuxName);
    }

    private static string ReadLinuxName(string[] files)
    {
        foreach (string file in files)
        {
            string prettyName = null;
            string name = null;
            try
            {
                foreach (string line in File.ReadLines(file))
                {
                    if (line.StartsWith("PRETTY_NAME=", StringComparison.Ordinal))
                        prettyName = Unquote(line, 12);
                    else if (line.StartsWith("NAME=", StringComparison.Ordinal))
                        name = Unquote(line, 5);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

            if (!string.IsNullOrEmpty(prettyName) && prettyName.Length <= MaxLength)
                return prettyName;
            if (!string.IsNullOrEmpty(name))
                return name;
        }

        return "Linux";
    }

    private static string Unquote(string line, int start) =>
        line.Substring(start).Trim('"', '\'', ' ');
}
