using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;
using LibGit2Sharp;
using Pulsar.Compiler;
using Pulsar.Shared.Assets;
using Pulsar.Shared.Network;
using Pulsar.Shared.Splash;

namespace Pulsar.Shared.Data;

[XmlType("GitHubPlugin")]
public class GitPlugin : SourcePlugin
{
    public override bool IsLocal => RepositoryUrl?.IsFile == true;

    public string Commit { get; set; }

    [XmlArray]
    [XmlArrayItem("Version")]
    public GitHubSource[] AlternateVersions { get; set; }

    public string RepoId
    {
        get => _repoId ?? Id;
        set => _repoId = value;
    }

    private Uri RepositoryUrl => GitRepo.GetUrl(selectedVersion?.Repo ?? RepoId);

    private string _repoId;
    private GitHubSource selectedVersion;

    public Uri GetRepositoryLink()
    {
        Uri url = RepositoryUrl;
        if (url?.Scheme != "ssh")
            return url;

        return new UriBuilder(Uri.UriSchemeHttps, url.Host, -1, url.AbsolutePath).Uri;
    }

    internal override void LoadData(Profile.Plugin config)
    {
        selectedVersion = null;
        if (string.IsNullOrWhiteSpace(config?.SelectedVersion))
            return;

        selectedVersion = AlternateVersions?.FirstOrDefault(x =>
            x.Name.Equals(config.SelectedVersion, StringComparison.OrdinalIgnoreCase)
        );
    }

    protected override Assembly GetAssembly()
    {
        string repo = selectedVersion?.Repo ?? RepoId;
        string commit = selectedVersion?.Commit ?? Commit;

        if (RepositoryUrl is { IsFile: true } url && !ObjectId.TryParse(commit, out _))
        {
            using Repository git = new(url.LocalPath);
            commit = GitRepo.GetLocalCommit(git, commit).Sha;
        }

        string fingerprint = GetFingerprint(repo, commit);

        if (DotNetBuild is not null)
        {
            void BuildWithDotNet(PluginCache cache)
            {
                using GitRepo git = new(repo, commit);
                git.CopyFiles(cache.BuildDirectory);
                BuildProject(cache, cache.BuildDirectory, git: git);
            }

            return LoadAssembly(fingerprint, BuildWithDotNet);
        }

        void Build(PluginCache cache)
        {
            using GitRepo git = new(repo, commit);
            ICompiler compiler = Tools.Compiler.Create();
            var files = git.GetFiles().Where(entry => AllowedSourcePath(entry.Path)).ToArray();
            int filesLoaded = 0;
            foreach (var (path, file) in files)
            {
                using Stream stream = file.GetContentStream();
                compiler.Load(stream, path);
                SplashManager.Instance?.SetBarValue(filesLoaded++ / (float)files.Length);
            }

            CompileSources(compiler, cache, git);
        }

        return LoadAssembly(fingerprint, Build);
    }

    private bool AllowedSourcePath(string path)
    {
        if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            return false;

        if (SourceDirectories is null || SourceDirectories.Length == 0)
            return true;

        foreach (string dir in SourceDirectories)
            if (path.StartsWith(dir, StringComparison.Ordinal))
                return true;

        return false;
    }

    private string GetFingerprint(string repo, string commit)
    {
        string context = string.Join(
            "\n",
            Id,
            repo,
            commit,
            string.Join(";", SourceDirectories ?? []),
            AssetResolver.GetDefinitionFingerprint(Assets),
            NuGetReferences?.GetFingerprint()
        );
        return Tools.GetStringHash(context);
    }

    public class GitHubSource
    {
        public string Name { get; set; }

        public string Commit { get; set; }

        public string Repo { get; set; }

        public GitHubSource() { }
    }
}
