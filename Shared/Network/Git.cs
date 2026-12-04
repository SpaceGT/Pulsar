using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Pulsar.Shared.Config;

namespace Pulsar.Shared.Network;

// Plugin and hub sources on any git server, through the git command line.
// Pulsar keeps a bare repository per URL and fetches only the commits it needs.
public static class Git
{
    // GitHub sources are "owner/repo", git sources are URLs or scp-like
    // "user@host:path", both of which contain a colon.
    public static bool IsUrl(string repo) => repo?.Contains(':') == true;

    // Repo of a source added in the UI: GitHub owner and repo name, or a git URL
    // typed into the owner field. The repo name then only names the source.
    public static string SourceRepo(string owner, string repo) =>
        IsUrl(owner) ? owner.Trim() : owner + "/" + repo;

    public static string SourceName(string owner, string repo)
    {
        if (!string.IsNullOrWhiteSpace(repo) || !IsUrl(owner))
            return repo;
        string name = owner.Trim().TrimEnd('/').Split('/', ':').Last();
        return name.EndsWith(".git") ? name.Substring(0, name.Length - 4) : name;
    }

    public static bool GetRepoHash(string url, string branch, out string hash)
    {
        hash = null;
        LogFile.WriteLine("Hashing " + url + " " + branch);

        try
        {
            string output = Run(null, "ls-remote", "--end-of-options", url, branch);
            string[][] refs =
            [
                .. output
                    .Split(['\n'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim().Split('\t')),
            ];

            hash = (
                refs.FirstOrDefault(x => x[1] == "refs/heads/" + branch)
                ?? refs.FirstOrDefault(x => x[1] == "refs/tags/" + branch + "^{}")
                ?? refs.FirstOrDefault()
            )?[0];

            if (hash is null)
                throw new InvalidOperationException($"No ref named {branch} in {url}");
        }
        catch (Exception e)
        {
            LogFile.Error("Error while fetching repository hash: " + e);
            return false;
        }

        return true;
    }

    // Zip of the tree at the reference, with one root folder like a GitHub zipball
    public static Stream GetRepoArchive(string url, string reference)
    {
        string repo = Fetch(url, reference, out string commit);
        MemoryStream output = new();
        Run(repo, output, "archive", "--format=zip", "--prefix=repo/", commit);
        output.Position = 0;
        return output;
    }

    public static Stream GetRepoFile(string url, string reference, string file)
    {
        string repo = Fetch(url, reference, out string commit);
        MemoryStream output = new();
        Run(repo, output, "cat-file", "blob", commit + ":" + file.TrimStart('/'));
        output.Position = 0;
        return output;
    }

    private static string Fetch(string url, string reference, out string commit)
    {
        string repo = Path.Combine(
            ConfigManager.Instance.PulsarDir,
            "Git",
            Tools.GetStringHash(url).Substring(0, 16)
        );

        if (!File.Exists(Path.Combine(repo, "HEAD")))
        {
            Directory.CreateDirectory(repo);
            Run(repo, "init", "--bare", "--quiet");
        }

        // A pinned commit that was fetched before needs no network
        if (TryRun(repo, out string local, "rev-parse", "--verify", reference + "^{commit}"))
        {
            commit = local.Trim();
            if (commit.StartsWith(reference, StringComparison.OrdinalIgnoreCase))
                return repo;
        }

        LogFile.WriteLine("Fetching " + url + " " + reference);
        Run(repo, "fetch", "--depth=1", "--no-tags", "--end-of-options", url, reference);
        commit = Run(repo, "rev-parse", "--verify", "FETCH_HEAD^{commit}").Trim();
        return repo;
    }

    private static bool TryRun(string folder, out string output, params string[] args)
    {
        try
        {
            output = Run(folder, args);
            return true;
        }
        catch (InvalidOperationException)
        {
            output = null;
            return false;
        }
    }

    private static string Run(string folder, params string[] args)
    {
        using MemoryStream output = new();
        Run(folder, output, args);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static void Run(string folder, Stream output, params string[] args)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "git",
            // safe.directory=*: see LocalFolderPlugin, the Pulsar folder may be owned by
            // another user than the one running the game or server.
            Arguments = "-c safe.directory=* " + string.Join(" ", args.Select(Quote)),
            WorkingDirectory = folder ?? ConfigManager.Instance.PulsarDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        // No terminal to answer a credential prompt, fail instead of hanging
        startInfo.Environment["GIT_TERMINAL_PROMPT"] = "0";

        using Process process = new() { StartInfo = startInfo };
        StringBuilder error = new();
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
                lock (error)
                    error.AppendLine(e.Data);
        };

        process.Start();
        process.BeginErrorReadLine();
        Task copy = process.StandardOutput.BaseStream.CopyToAsync(output);

        if (!process.WaitForExit(ConfigManager.Instance.Core.DownloadTimeout))
        {
            process.Kill();
            throw new TimeoutException("git " + args[0] + " timed out");
        }
        process.WaitForExit();
        copy.Wait();

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"git {args[0]} failed with exit code {process.ExitCode}: {error}".TrimEnd()
            );
    }

    private static string Quote(string arg)
    {
        if (arg.Any(c => c == '"' || char.IsControl(c)))
            throw new ArgumentException("Unsupported character in git argument: " + arg);
        return arg.Length > 0 && !arg.Any(char.IsWhiteSpace) ? arg : '"' + arg + '"';
    }
}
