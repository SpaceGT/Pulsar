using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using Microsoft.Win32;
using Pulsar.Shared;
using Pulsar.Protocol.Interface;
using Pulsar.Shared.Arguments;

namespace Pulsar.Modern.Launcher;

internal class Folder
{
    private const string registryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App {0}";
    private const string registryName = "InstallLocation";
    private const string se2Launcher = "SpaceEngineers2.exe";
    private static readonly HashSet<string> se2Files =
    [
        se2Launcher,
        "Game2.Game.dll",
        "VRage.Core.dll",
    ];

    // Both installs ship the same Game2 folder layout under their own Steam app.
    private record SteamApp(uint Id, string InstallDir, string Name);

    private static readonly SteamApp Retail = new(1133870u, "SpaceEngineers2", "Space Engineers 2");
    private static readonly SteamApp Playtest = new(5568860u, "SpaceEngineers2Playtest", "Space Engineers 2 Playtest");

    // -4dawt1 forces retail SE2 (4.1), -4dawt2 the Playtest (4.2), otherwise retail is preferred.
    private static SteamApp[] Candidates =>
        Flags.Current.Game41 ? [Retail]
        : Flags.Current.Game42 ? [Playtest]
        : [Retail, Playtest];

    public static string GetGame2() =>
        FromOverride()
        ?? FromSteamArgs()
        ?? FromInstalls();

    // With both installed and nothing else deciding, ask on the splash screen.
    private static string FromInstalls()
    {
        var installs = Candidates
            .Select(app => (app, path: FromSteamFiles(app) ?? FromRegistry(app)))
            .Where(x => x.path is not null)
            .ToArray();
        if (installs.Length <= 1)
            return installs.FirstOrDefault().path;

        ChoiceOption[] options = installs
            .Select(x => new ChoiceOption { Name = x.app.Name, Detail = $"Version {Game.GetGameVersion(x.path)}" })
            .ToArray();
        int pick = Tools.Interface.ShowSplashChoice("Which game do you want to launch?", options);
        return installs[Math.Clamp(pick, 0, installs.Length - 1)].path;
    }

    private static bool IsGame2(string path)
    {
        if (!Directory.Exists(path))
            return false;

        foreach (string file in se2Files)
            if (!File.Exists(Path.Combine(path, file)))
                return false;

        return true;
    }

    // The forced version must win over whichever app Steam happened to launch.
    private static bool IsCandidate(string game2) =>
        Candidates.Any(app =>
            string.Equals(Path.GetFileName(Path.GetDirectoryName(game2.TrimEnd('\\', '/'))), app.InstallDir, StringComparison.OrdinalIgnoreCase));

    private static string TryConvertUnix(string path)
    {
        // We assume paths in this context refer to the Unix system root
        // rather then the current root of the Proton prefix.
        // Backslashes matter: some Game2 loaders reject a Z: path written with forward slashes.

        if (Tools.IsProton() && path.StartsWith('/'))
            return "Z:" + path.Replace('/', '\\');

        return path;
    }

    private static string FromRegistry(SteamApp app)
    {
        if (!Tools.IsWindows())
            return null;

        using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

        using var key = baseKey.OpenSubKey(string.Format(registryKey, app.Id));
        if (key is null)
            return null;

        var installLocation = key.GetValue(registryName) as string;
        if (string.IsNullOrWhiteSpace(installLocation))
            return null;

        string path = Path.Combine(installLocation, "Game2");
        if (!IsGame2(path))
            return null;

        return path;
    }

    private static string FromOverride()
    {
        if (Flags.Current.Game2 is not string path)
            return null;

        if (!Path.IsPathRooted(path))
        {
            string currentPath = Assembly.GetExecutingAssembly().Location;
            string currentDir = Path.GetDirectoryName(currentPath);
            path = Path.Combine(currentDir, path);
        }
        else
            path = TryConvertUnix(path);

        if (!IsGame2(path))
            return null;

        return Path.GetFullPath(path);
    }

    private static string FromSteamArgs()
    {
        // The original command (which includes a path to seLauncher) will
        // be present if substituted in with Steam's %command% argument.

        IEnumerable<string> sePaths = Environment
            .GetCommandLineArgs()
            .Where(arg => arg.Contains("Game2") && arg.Contains(se2Launcher))
            .Select(TryConvertUnix)
            .Select(Path.GetDirectoryName);

        foreach (string path in sePaths)
            if (IsGame2(path) && IsCandidate(path))
                return path;

        return null;
    }

    private static string FromSteamFiles(SteamApp app)
    {
        // VDF files within Proton prefixes are unreliable.
        if (Tools.IsProton())
            return null;

        string steamPath = Steam.GetSteamPath();
        if (steamPath is null)
            return null;

        string libraryPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
        VProperty libraries = VdfConvert.Deserialize(File.ReadAllText(libraryPath));

        foreach (var library in libraries.Value.Children<VProperty>())
        {
            var data = (VObject)library.Value;
            var apps = (VObject)data["apps"];
            if (!apps.ContainsKey(app.Id.ToString()))
                continue;

            string targetPath = data.Value<string>("path");
            string game2 = Path.Combine(targetPath, "steamapps", "common", app.InstallDir, "Game2");

            if (IsGame2(game2))
                return game2;
        }

        return null;
    }
}
