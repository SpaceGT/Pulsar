using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Compiler;

internal static class DotNetBuild
{
    private static readonly Lazy<bool> sdk = new(() => Tools.CanRun("dotnet", "--version"));

    public static bool IsAvailable => sdk.Value;

    public static void Run(string folder, string project, PluginCache cache, bool debug = false)
    {
        string temporary = null;
        try
        {
            string path = PrepareProject(folder, project, cache, out temporary);
            Build(path, cache, debug);
        }
        finally
        {
            if (temporary is not null)
                File.Delete(temporary);
        }
    }

    private static string PrepareProject(
        string folder,
        string project,
        PluginCache cache,
        out string temporary
    )
    {
        temporary = null;
        string xml = project.TrimStart();
        bool inline = xml.StartsWith("<", StringComparison.Ordinal);

        if (inline)
            project = Path.GetFileName(cache.RootDirectory) + ".csproj";

        string path = Path.GetFullPath(Path.Combine(folder, project.Replace('\\', '/')));

        if (
            Path.IsPathRooted(project)
            || Tools.GetRelativePath(folder, path) is null
            || path.IndexOf('"') >= 0
            || !inline && !File.Exists(path)
        )
            throw new FileNotFoundException($"Expected a project file under '{folder}'.", project);

        if (inline)
        {
            using FileStream stream = new(path, FileMode.CreateNew);
            temporary = path;
            using StreamWriter writer = new(stream);
            writer.Write(xml);
        }

        return path;
    }

    private static void Build(string project, PluginCache cache, bool debug)
    {
        Assembly entry = Assembly.GetEntryAssembly();
        string flavour = entry.GetName().Name;
        string pulsar = Path.GetDirectoryName(entry.Location);
        string game = flavour == "Modern" ? "Game2" : "Bin64";
        string gameDir = ConfigManager.Instance.GameDir.TrimEnd(Path.DirectorySeparatorChar);
        string platform = Tools.IsWindows() ? "Windows" : "Linux";
        string configuration = debug ? "Debug" : "Release";
        string arguments =
            $"build \"{project}\" -c {configuration} -p:TargetPlatform={platform} "
            + $"-p:{game}=\"{gameDir}\" -p:Pulsar=\"{pulsar}\" "
            + $"-p:PulsarFlavour={flavour} -p:PulsarOutput=\"{cache.BinDirectory}\"";

        ProcessStartInfo startInfo = new()
        {
            FileName = "dotnet",
            Arguments = arguments,
            WorkingDirectory = Path.GetDirectoryName(project),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        LogFile.WriteLine($"Running dotnet {arguments}");
        using Process process = new() { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            throw new InvalidOperationException(
                $"Cannot build '{project}'. Install the .NET SDK and add dotnet to PATH.",
                e
            );
        }

        Task<string> error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        LogFile.WriteLine(output + error.GetAwaiter().GetResult());

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"dotnet build failed for '{project}'.");

        if (!Tools.IsManagedDll(cache.DllFile))
            throw new InvalidDataException($"'{project}' must produce '{cache.DllFile}'.");
    }
}
