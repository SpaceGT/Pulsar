using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Mono.Cecil;
using Newtonsoft.Json;
using Pulsar.Compiler;
using Pulsar.Interface;
using Pulsar.Protocol.Interface;
#if NETCOREAPP
using System.Runtime.Versioning;
#endif

namespace Pulsar.Shared;

public interface IExternalTools
{
    void OnMainThread(Action action);
}

public static class Tools
{
    public static IExternalTools External { get; private set; }
    public static ICompilerFactory Compiler { get; private set; }
    public static InterfaceClient Interface { get; private set; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string moduleName);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, string procName);

    public static void EarlyInit(InterfaceClient interfaceClient)
    {
        Interface = interfaceClient;
    }

    public static void Init(IExternalTools external, ICompilerFactory compiler)
    {
        External = external;
        Compiler = compiler;
    }

    public static bool IsManagedDll(string file)
    {
        bool isDll = Path.GetExtension(file).Equals(".dll", StringComparison.OrdinalIgnoreCase);
        if (!File.Exists(file) || !isDll)
            return false;

        try
        {
            using var _ = AssemblyDefinition.ReadAssembly(file);
            return true;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }

    public static string GetFileHash(string file)
    {
        using var sha = SHA256.Create();
        using FileStream fileStream = new(file, FileMode.Open, FileAccess.Read);
        return GetHash(fileStream, sha);
    }

    public static string GetStringHash(string text)
    {
        using var sha = SHA256.Create();
        using MemoryStream memory = new(Encoding.UTF8.GetBytes(text));
        return GetHash(memory, sha);
    }

    public static string GetHash(Stream input, HashAlgorithm hash)
    {
        byte[] data = hash.ComputeHash(input);
        StringBuilder sb = new(2 * data.Length);
        foreach (byte b in data)
            sb.AppendFormat("{0:x2}", b);
        return sb.ToString();
    }

    public static string GetFolderHash(string folderPath, string glob = "*")
    {
        if (!Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"Cannot hash non-existent folder: {folderPath}");

        IEnumerable<string> files = Directory
            .GetFiles(folderPath, glob, SearchOption.AllDirectories)
            .OrderBy(Path.GetFileName);

        StringBuilder hashBuilder = new();
        foreach (string path in files)
            hashBuilder.Append(GetFileHash(path));

        return GetStringHash(hashBuilder.ToString());
    }

    public static string GetClipboard()
    {
        try
        {
            return Interface.GetClipboard();
        }
        catch (Exception e)
        {
            LogFile.Error("Error while reading clipboard: " + e);
            return string.Empty;
        }
    }

    public static string DateToString(DateTime? lastCheck)
    {
        if (lastCheck is null)
            return "Never";

        TimeSpan time = DateTime.UtcNow - lastCheck.Value;

        if (time.TotalMinutes < 5)
            return "Just Now";

        if (time.TotalHours < 1)
            return $"{time.Minutes} minutes ago";

        if (time.Hours == 1)
            return $"{time.Hours} hour ago";

        if (time.TotalDays < 1)
            return $"{time.Hours} hours ago";

        if (time.Days == 1)
            return $"{time.Days} day ago";

        return $"{time.Days} days ago";
    }

    public static void OpenFileDialog(
        string title,
        string directory,
        FilePickerFilter[] filters,
        Action<string> onOk
    )
    {
        Task.Run(() =>
        {
            try
            {
                string file = Interface.OpenFile(title, directory, filters);
                if (!string.IsNullOrWhiteSpace(file))
                    External.OnMainThread(() => onOk(file));
            }
            catch (Exception e)
            {
                LogFile.Error("Error while opening file dialog: " + e);
            }
        });
    }

    public static void OpenFolderDialog(string title, Action<string> onOk)
    {
        Task.Run(() =>
        {
            try
            {
                string folder = Interface.OpenFolder(title);
                if (!string.IsNullOrWhiteSpace(folder))
                    External.OnMainThread(() => onOk(folder));
            }
            catch (Exception e)
            {
                LogFile.Error("Error while opening folder dialog: " + e);
            }
        });
    }

    public static PromptResult ShowCrashPrompt(string game) =>
        ShowMessageBox(
            $"{game} hit an unhandled error and has to close.\n\n"
                + "Plugins or Pulsar may have caused this, so report it in Pulsar's Discord server, not to Keen. "
                + "Running the game without Pulsar shows whether Pulsar is involved.\n\n"
                + "Open the Pulsar and game logs now?",
            PromptButtons.YesNo,
            PromptIcon.Error,
            "Game crashed"
        );

    public static PromptResult ShowMessageBox(
        string message,
        PromptButtons buttons,
        PromptIcon icon,
        string caption = "Pulsar"
    )
    {
        try
        {
            return Interface.ShowPrompt(message, buttons, icon, caption);
        }
        catch (Exception e)
        {
            LogFile.Error("Error while opening message box: " + e);
            return buttons == PromptButtons.Ok ? PromptResult.Ok : PromptResult.Cancel;
        }
    }

    public static IEnumerable<string> GetFiles(
        string path,
        string[] includeGlobs,
        string[] excludeGlobs
    )
    {
        IEnumerable<string> included = includeGlobs.SelectMany(pattern =>
            Directory.EnumerateFiles(path, pattern)
        );

        IEnumerable<string> excluded = excludeGlobs.SelectMany(pattern =>
            Directory.EnumerateFiles(path, pattern)
        );

        return included
            .Except(excluded, StringComparer.OrdinalIgnoreCase)
            .Select(Path.GetFileNameWithoutExtension);
    }

    public static string CleanFileName(string name)
    {
        HashSet<char> invalid = [.. Path.GetInvalidFileNameChars()];
        StringBuilder newName = new();

        foreach (char character in name)
        {
            if (invalid.Contains(character))
                newName.Append('-');
            else
                newName.Append(character);
        }

        return newName.ToString();
    }

    public static string GetRelativePath(string folder, string path)
    {
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(path))
            return null;

#if NETFRAMEWORK
        string fullFolder = Path.GetFullPath(folder).TrimEnd('\\', '/');
        string fullPath = Path.GetFullPath(path);
        if (fullPath.Equals(fullFolder, StringComparison.OrdinalIgnoreCase))
            return string.Empty;

        fullFolder += '\\';
        if (!fullPath.StartsWith(fullFolder, StringComparison.OrdinalIgnoreCase))
            return null;

        return fullPath.Substring(fullFolder.Length);
#else
        string relativePath = Path.GetRelativePath(folder, path);
        if (relativePath == ".")
            return string.Empty;

        string parent = ".." + Path.DirectorySeparatorChar;
        if (
            Path.IsPathRooted(relativePath)
            || relativePath == ".."
            || relativePath.StartsWith(parent)
        )
            return null;

        return relativePath;
#endif
    }

    public static bool PathsEqual(string first, string second)
    {
        char[] separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

        StringComparer comparer = IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        string firstPath = Path.GetFullPath(first).TrimEnd(separators);
        string secondPath = Path.GetFullPath(second).TrimEnd(separators);

        return comparer.Equals(firstPath, secondPath);
    }

    public static void ShowInFileManager(string path)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path) && !Directory.Exists(path))
            return;

        if (IsWindows())
        {
            string arguments = File.Exists(path) ? $"/select, \"{path}\"" : $"\"{path}\"";
            Process.Start(
                new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = false }
            );
        }
        else
        {
            if (File.Exists(path))
                path = Path.GetDirectoryName(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }

    public static T DeepCopy<T>(T obj)
    {
        string json = JsonConvert.SerializeObject(obj);
        return JsonConvert.DeserializeObject<T>(json);
    }

    public static void Shuffle<T>(IList<T> items)
    {
        T[] shuffled = [.. items.OrderBy(_ => Guid.NewGuid())];
        for (int i = 0; i < items.Count; i++)
            items[i] = shuffled[i];
    }

    public static string RemoveAll(string text, IEnumerable<string> tokens)
    {
        foreach (string t in tokens)
            text = text.Replace(t, "");
        return text;
    }

    public static string RemoveIndent(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        string[] lines = value.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);

        // Ignore the first newline and its leading whitespace
        if (string.IsNullOrWhiteSpace(lines[0]))
            lines = [.. lines.Skip(1)];

        int indent = lines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.TakeWhile(char.IsWhiteSpace).Count())
            .DefaultIfEmpty()
            .Min();

        for (int i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                lines[i] = "";
            else
                lines[i] = lines[i].Substring(indent).TrimEnd();
        }

        return string.Join("\n", lines);
    }

    public static List<string> GetRestartArgs(string executable)
    {
        List<string> args = [.. Environment.GetCommandLineArgs()];
        string originalName = Path.GetFileNameWithoutExtension(args[0]);
        string executableName = Path.GetFileNameWithoutExtension(executable);

        // First "argument" is the invoked executable
        // Preserve if invoked via `dotnet` or drop if invoking directly.
        if (originalName.Equals(executableName, StringComparison.OrdinalIgnoreCase))
            args.RemoveAt(0);

        return args;
    }

#if NETCOREAPP
    [SupportedOSPlatformGuard("windows")]
#endif
    public static bool IsWindows() => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    public static bool IsMono() => Type.GetType("Mono.Runtime") is not null;

    public static string RuntimeIdentifier =>
        (IsWindows() ? "win-" : "linux-")
        + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    public static string Platform =>
        IsProton() ? "Proton"
        : IsWindows() ? "Windows"
        : "Linux";

    public static string Runtime => IsMono() ? "Mono"
#if NETFRAMEWORK
            : "CLR";
#else
            : "CoreCLR";
#endif

    public static IEnumerable<string> GetCompilationSymbols(bool trusted)
    {
#if NETCOREAPP
        yield return "NETCOREAPP";
#endif

        if (!IsWindows())
            yield return "LINUX";

        if (!trusted)
            yield break;

#if NETFRAMEWORK
        yield return "NETFRAMEWORK";
#endif

        yield return "PULSAR";
    }

    public static bool IsSupportedEnvironment(string runtimes, string platforms) =>
        IsSupportedValue(runtimes, Runtime) && IsSupportedValue(platforms, Platform);

    private static bool IsSupportedValue(string supportedValues, string value) =>
        string.IsNullOrWhiteSpace(supportedValues)
        || supportedValues
            .Split([';', ','], StringSplitOptions.RemoveEmptyEntries)
            .Any(x => x.Trim().Equals(value, StringComparison.OrdinalIgnoreCase));

    public static bool IsProton() =>
        IsWindows()
        && GetProcAddress(GetModuleHandle("ntdll.dll"), "wine_get_version") != IntPtr.Zero;

    private static string hostOsName;

    // "Windows", or the distribution name on Linux ("Bazzite", "Arch Linux", ...).
    // A Windows process under Wine/Proton still has the Linux root mounted on Z:, so /etc/os-release answers both cases.
    public static string HostOsName() => hostOsName ??= DetectHostOsName();

    private static string DetectHostOsName()
    {
        // Steam runs games inside the Steam Linux Runtime container, whose own os-release says "Steam Runtime".
        // The host's is mounted at /run/host.
        string[] candidates = IsWindows()
            ? [@"Z:\run\host\etc\os-release", @"Z:\etc\os-release"]
            : ["/run/host/etc/os-release", "/etc/os-release"];

        foreach (string path in candidates)
        {
            string name = ReadOsReleaseName(path);
            if (!string.IsNullOrEmpty(name) && name != "Steam Runtime")
                return name;
        }

        return IsWindows() && !IsProton() ? "Windows" : "Linux";
    }

    private static string ReadOsReleaseName(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;
            foreach (string line in File.ReadLines(path))
                if (line.StartsWith("NAME=", StringComparison.Ordinal))
                    return line.Substring("NAME=".Length).Trim().Trim('"');
        }
        catch
        {
            // Not being able to name the OS is never worth failing a menu over.
        }
        return null;
    }

    public static string ExecutableExtension => IsWindows() ? ".exe" : ".bin";
}
