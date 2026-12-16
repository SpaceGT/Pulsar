using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using LibGit2Sharp;
using Pulsar.Compiler;
using Pulsar.Shared.Assets;
using Pulsar.Shared.Config;
using Pulsar.Shared.Splash;

namespace Pulsar.Shared.Data;

public class FolderPlugin : SourcePlugin
{
    public override bool IsLocal => true;
    private string[] sourceDirectories;
    private LocalFolderConfig settings;

    public string Folder;

    public FolderPlugin(string folder, string file)
    {
        Id = new DirectoryInfo(folder).Name;
        Folder = folder;
        Status = PluginStatus.None;
        FriendlyName = Id;

        if (file is not null)
            ReadDataFile(Path.Combine(Folder, file), LoadDescriptor);

        settings = new() { Id = Id };
    }

    private void LoadDescriptor(GitPlugin plugin)
    {
        sourceDirectories = plugin
            .SourceDirectories?.Select(path =>
                Path.Combine(Folder, path).Replace('\\', '/').TrimEnd('/') + "/"
            )
            .ToArray();

        DotNetBuild = plugin.DotNetBuild;
        NuGetReferences = plugin.NuGetReferences;
        Publicize = plugin.Publicize;
        DoNotPublicize = plugin.DoNotPublicize;
    }

    public override void LoadData(PluginDataConfig config)
    {
        if (config is not LocalFolderConfig folderConfig)
            return;

        settings = Tools.DeepCopy(folderConfig);
    }

    public override Assembly GetAssembly()
    {
        if (!Directory.Exists(Folder))
            throw new DirectoryNotFoundException("Unable to find directory '" + Folder + "'");

        bool debug = settings.DebugBuild;
        if (DotNetBuild is not null)
            return LoadAssembly(Folder, cache => BuildProject(cache, Folder, debug));

        string[] projectFiles = [.. GetProjectFilesGit(Folder) ?? GetProjectFilesFallback(Folder)];
        if (projectFiles.Length == 0)
            throw new IOException("No files were found in the directory specified.");

        void Build(PluginCache cache)
        {
            ICompiler compiler = Tools.Compiler.Create(debug);
            int filesLoaded = 0;
            foreach (string file in projectFiles)
            {
                using FileStream fileStream = File.OpenRead(file);
                string relFile = GetRelativePath(file);
                compiler.Load(fileStream, relFile, debug ? file : null);
                SplashManager.Instance?.SetBarValue(filesLoaded++ / (float)projectFiles.Length);
            }

            string message =
                $"Compiling files for {this} from {Folder}:\n"
                + string.Join(", ", projectFiles.Select(GetRelativePath));

            LogFile.WriteLine(message);

            CompileSources(compiler, cache, folder: Folder);
        }

        return LoadAssembly(GetCacheHash(projectFiles, debug), Build);
    }

    private string GetCacheHash(IEnumerable<string> projectFiles, bool debug)
    {
        string sources = string.Join(
            "\n",
            projectFiles
                .OrderBy(GetRelativePath, StringComparer.Ordinal)
                .Select(file => GetRelativePath(file) + ":" + Tools.GetFileHash(file))
        );

        string context = string.Join(
            "\n",
            Path.GetFullPath(Folder),
            sources,
            FriendlyName,
            debug,
            NuGetReferences?.GetFingerprint(),
            AssetResolver.GetDevfolderFingerprint(Assets, Folder)
        );

        return Tools.GetStringHash(context);
    }

    private IEnumerable<string> GetProjectFilesGit(string folder)
    {
        try
        {
            if (Repository.Discover(folder) is not string path)
                return null;

            using Repository repo = new(path);
            string root = repo.Info.WorkingDirectory;
            if (Tools.GetRelativePath(root, folder) is not string relative)
                return null;

            StatusOptions options = new()
            {
                Show = StatusShowOption.WorkDirOnly,
                IncludeUnaltered = true,
                IncludeIgnored = false,
                ExcludeSubmodules = true,
                DisablePathSpecMatch = true,
            };

            if (relative.Length > 0)
                options.PathSpec = [relative.Replace(Path.DirectorySeparatorChar, '/')];

            return repo.RetrieveStatus(options)
                .Where(entry => entry.FilePath.EndsWith(".cs", StringComparison.Ordinal))
                .Select(entry => Path.GetFullPath(Path.Combine(root, entry.FilePath)))
                .Where(file => IsValidProjectFile(file) && File.Exists(file));
        }
        catch (LibGit2SharpException e)
        {
            LogFile.Warn($"Scanning {folder} without Git ignore rules: {e.Message}");
            return null;
        }
    }

    private IEnumerable<string> GetProjectFilesFallback(string folder)
    {
        char sep = Path.DirectorySeparatorChar;
        return Directory
            .EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(x =>
                !x.Contains(sep + "bin" + sep)
                && !x.Contains(sep + "obj" + sep)
                && IsValidProjectFile(x)
            );
    }

    private bool IsValidProjectFile(string file)
    {
        if (sourceDirectories is null || sourceDirectories.Length == 0)
            return true;

        file = file.Replace('\\', '/');
        foreach (string dir in sourceDirectories)
            if (file.StartsWith(dir))
                return true;

        return false;
    }

    public override void UpdateProfile(Profile draft, bool enabled)
    {
        base.UpdateProfile(draft, enabled);

        if (enabled)
            draft.DevFolder.Add(new() { Id = Id });
    }

    private string GetRelativePath(string file) => Tools.GetRelativePath(Folder, file) ?? file;
}
