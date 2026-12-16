using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using LibGit2Sharp;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Config;

namespace Pulsar.Shared.Network;

internal sealed class GitRepo : IDisposable
{
    private Repository repository;
    private readonly Dictionary<string, GitRepo> submodules = [];

    public Commit Commit { get; }

    public GitRepo(string repo, string revision)
    {
        if (GetUrl(repo) is not Uri url)
            throw new ArgumentException("Expected an HTTPS or SSH URL, owner/repo or local path.");

        try
        {
            Commit = Open(url, revision);
            LoadSubmodules(url);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private Commit Open(Uri url, string revision)
    {
        if (url.IsFile)
        {
            repository = new Repository(url.LocalPath);
            return GetLocalCommit(repository, revision);
        }

        string path = GetDirectory(url);
        string key = Tools.IsWindows() ? path.ToUpperInvariant() : path;
        using Mutex mutex = new(false, "Pulsar.Git." + Tools.GetStringHash(key));

        try
        {
            mutex.WaitOne();
        }
        catch (AbandonedMutexException) { }

        try
        {
            if (!Repository.IsValid(path))
                Repository.Init(path, isBare: true);

            repository = new Repository(path);
            return GetCommit(url, revision);
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    public static Commit GetLocalCommit(Repository git, string revision)
    {
        if (string.IsNullOrWhiteSpace(revision))
            revision = "HEAD";

        return git.Lookup<Commit>(revision + "^{commit}")
            ?? throw new InvalidDataException($"Git revision '{revision}' not found.");
    }

    public static Uri GetUrl(string repo)
    {
        if (repo is not null && Regex.IsMatch(repo, @"\A[\w.-]+/[\w.-]+\z"))
            repo = "https://github.com/" + repo;

        if (
            !Uri.TryCreate(repo, UriKind.Absolute, out Uri url)
            || url.Query.Length != 0
            || url.Fragment.Length != 0
            || url.AbsolutePath.Trim('/').Length == 0
        )
            return null;

        return url.Scheme switch
        {
            "ssh" when url.Host.Length != 0 && !url.UserInfo.Contains(":") => url,
            "https" or "file" when url.UserInfo.Length == 0 => url,
            _ => null,
        };
    }

    private static string GetDirectory(Uri url)
    {
        string path = url.AbsolutePath.Substring(1);
        if (url.Authority == "github.com")
            path = Regex.Replace(path.TrimEnd('/').ToLowerInvariant(), @"\.git$", "");

        string root = Path.GetDirectoryName(ConfigManager.Instance.PulsarDir);
        string host = GetDirectoryName(url.Authority.Replace(':', '+'));
        string directory = Path.Combine(root, "Sources", host);
        string[] parts = path.Split('/');

        for (int i = 0; i < parts.Length; i++)
        {
            string name = GetDirectoryName(parts[i]);
            if (i < parts.Length - 1 && name.EndsWith(".git", StringComparison.Ordinal))
                name += "~";

            directory = Path.Combine(directory, name);
        }

        return directory + ".git";
    }

    private static string GetDirectoryName(string name)
    {
        const string valid = @"\A[a-z0-9._+-]{0,250}[a-z0-9_+-]\z";
        const string device = @"\A(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|\z)";

        if (Regex.IsMatch(name, valid) && !Regex.IsMatch(name, device))
            return name;

        return "~" + Tools.GetStringHash(name);
    }

    private Commit GetCommit(Uri url, string revision)
    {
        bool shortHash = revision is not null && Regex.IsMatch(revision, @"\A[0-9a-fA-F]{4,39}\z");
        bool fullHash = ObjectId.TryParse(revision, out ObjectId id);

        Commit Lookup()
        {
            if (fullHash)
                return repository.Lookup<Commit>(id);

            string reference = shortHash ? revision : "FETCH_HEAD^{commit}";
            return repository.Lookup<Commit>(reference);
        }

        Commit commit = null;
        if (fullHash || shortHash)
            commit = Lookup();

        if (commit is null)
        {
            const string unsupported = "cannot fetch a specific object from the remote repository";
            try
            {
                GitTransport.Fetch(repository, url, revision, shortHash);
            }
            catch (LibGit2SharpException e) when (fullHash && e.Message == unsupported)
            {
                GitTransport.Fetch(repository, url, revision, fetchRefs: true);
            }

            commit = Lookup();
        }

        if (commit is null || shortHash && !commit.Id.StartsWith(revision))
            throw new InvalidDataException($"Git revision '{revision}' was not found in {url}.");

        string pin = "refs/pulsar/" + commit.Sha;
        if (repository.Refs[pin] is null)
            repository.Refs.Add(pin, commit.Id);

        return commit;
    }

    public Blob GetFile(string path) => GetEntry(path, out _) as Blob;

    public IEnumerable<(string Path, Blob File)> GetFiles(string folder = null)
    {
        if (folder is null)
            return GetFiles(Commit.Tree, "");

        if (GetEntry(folder, out GitRepo owner) is not Tree tree)
            throw new DirectoryNotFoundException($"Git directory '{folder}' was not found.");

        return owner.GetFiles(tree, "");
    }

    public bool CopyFiles(string directory, string folder = null)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        bool copied = false;
        foreach (var (relativePath, file) in GetFiles(folder))
        {
            string[] parts = relativePath.Split('/');
            if (parts.Any(part => part is "." or ".." || part.IndexOfAny(invalid) >= 0))
                throw new InvalidDataException($"Invalid repository path: {relativePath}");

            CopyBlob(file, Path.Combine(directory, relativePath));
            copied = true;
        }

        return copied;
    }

    public static void CopyBlob(Blob blob, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        using Stream input = blob.GetContentStream();
        using FileStream output = new(destination, FileMode.CreateNew);
        input.CopyTo(output);
    }

    private GitObject GetEntry(string path, out GitRepo owner)
    {
        owner = this;
        GitObject current = Commit.Tree;
        foreach (string part in path.Split('/'))
        {
            if (current is not Tree tree)
                return null;

            current = owner.Resolve(tree[part], out owner);
        }

        return current;
    }

    private IEnumerable<(string Path, Blob File)> GetFiles(Tree tree, string prefix)
    {
        foreach (TreeEntry entry in tree)
        {
            string path = prefix + entry.Name;
            GitObject target = Resolve(entry, out GitRepo owner);

            if (target is Blob file)
                yield return (path, file);

            if (target is Tree folder)
                foreach (var child in owner.GetFiles(folder, path + "/"))
                    yield return child;
        }
    }

    private GitObject Resolve(TreeEntry entry, out GitRepo owner)
    {
        owner = this;
        if (entry?.TargetType != TreeEntryTargetType.GitLink)
            return entry?.Target;

        if (!submodules.TryGetValue(entry.Path, out owner))
            throw new InvalidDataException($"Missing submodule URL for '{entry.Path}'.");

        return owner.Commit.Tree;
    }

    private void LoadSubmodules(Uri url)
    {
        if (Commit.Tree[".gitmodules"]?.Target is not Blob file)
            return;

        // LibGit2Sharp follows config includes on the local filesystem.
        const string include = @"\[\s*include(?:if)?[.\]\s]";
        string text = file.GetContentText();

        if (Regex.IsMatch(text, include, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidDataException("Includes are not supported in .gitmodules.");

        string temp = Path.GetTempFileName();
        try
        {
            File.WriteAllText(temp, text);
            using Configuration config = Configuration.BuildFrom(temp);
            foreach (ConfigurationEntry<string> entry in config.Find(@"^submodule\.(.*\.)?path$"))
            {
                string path = entry.Value;
                if (Commit.Tree[path]?.Target is not GitLink link)
                    continue;

                string key = entry.Key.Substring(0, entry.Key.Length - 4) + "url";
                string address = config.Get<string>(key, ConfigurationLevel.Local)?.Value;

                if (string.IsNullOrWhiteSpace(address) || submodules.ContainsKey(path))
                    throw new InvalidDataException(
                        $"Invalid submodule configuration for '{path}'."
                    );

                if (url.IsFile && repository.Info.WorkingDirectory is string root)
                {
                    string folder = Path.Combine(root, path);
                    if (Repository.IsValid(folder))
                        address = folder;
                }

                bool relative =
                    address.StartsWith("./", StringComparison.Ordinal)
                    || address.StartsWith("../", StringComparison.Ordinal);

                if (relative)
                    address = url.AbsoluteUri.TrimEnd('/') + "/" + address;
                else if (
                    !Uri.TryCreate(address, UriKind.Absolute, out Uri target)
                    || !url.IsFile && target.IsFile
                )
                    throw new InvalidDataException($"Invalid submodule URL '{address}'.");

                submodules.Add(path, new GitRepo(address, link.Sha));
            }
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public void Dispose()
    {
        foreach (GitRepo submodule in submodules.Values)
            submodule.Dispose();

        repository?.Dispose();
    }
}

file static class GitTransport
{
    private const int SetServerConnectTimeout = 39;
    private const int SetServerTimeout = 41;

    // LibGit2Sharp does not expose libgit2's connect and socket inactivity timeouts.
    [DllImport(
        "git2-5853918",
        EntryPoint = "git_libgit2_opts",
        CallingConvention = CallingConvention.Cdecl
    )]
    private static extern int SetOption(int option, int timeout);

    static GitTransport()
    {
        int configured = ConfigManager.Instance.Core.NetworkTimeout;
        int timeout = configured == Timeout.Infinite ? 0 : Math.Max(1, configured);
        SetOption(SetServerConnectTimeout, timeout);
        SetOption(SetServerTimeout, timeout);
    }

    public static void Fetch(Repository repository, Uri url, string revision, bool fetchRefs)
    {
        if (!Reference.IsValidName("refs/heads/" + revision))
            throw new ArgumentException($"Invalid Git revision: {revision}");

        if (Flags.Current.SecureShell && url.Scheme == Uri.UriSchemeHttps)
            url = new UriBuilder("ssh", url.Host, -1, url.AbsolutePath) { UserName = "git" }.Uri;

        RemoteCollection remotes = repository.Network.Remotes;
        Remote remote = remotes["origin"] ?? remotes.Add("origin", url.AbsoluteUri);
        FetchOptions options = new() { TagFetchMode = TagFetchMode.None };

        if (remote.Url != url.AbsoluteUri)
            remotes.Update(remote.Name, updater => updater.Url = url.AbsoluteUri);

        if (
            url.GetLeftPart(UriPartial.Authority) == "https://github.com"
            && !string.IsNullOrWhiteSpace(GitHub.Token)
        )
            options.CredentialsProvider = GetCredentials;

        string[] refspecs = fetchRefs
            ? ["+refs/heads/*:refs/remotes/origin/*", "+refs/tags/*:refs/remotes/tags/*"]
            : [revision];

        LogFile.WriteLine($"Fetching {url} at {revision}");
        Commands.Fetch(repository, remote.Name, refspecs, options, null);
    }

    private static Credentials GetCredentials(
        string address,
        string username,
        SupportedCredentialTypes types
    )
    {
        if (new Uri(address).GetLeftPart(UriPartial.Authority) != "https://github.com")
            throw new InvalidOperationException("GitHub credentials require a GitHub remote.");

        return new UsernamePasswordCredentials
        {
            Username = "x-access-token",
            Password = GitHub.Token,
        };
    }
}
