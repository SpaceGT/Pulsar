using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.ReactiveUI;
using HarmonyLib;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;
using Pulsar.Compiler;
using Pulsar.Interface;
using Pulsar.Modern.Launcher;
using Pulsar.Modern.Loader;
using Pulsar.Protocol.Interface;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Config;
using Pulsar.Shared.Splash;
using SharedLauncher = Pulsar.Shared.Launcher;
using SharedLoader = Pulsar.Shared.Loader;
using Tools = Pulsar.Shared.Tools;

namespace Pulsar.Modern;

static class Program
{
    class ExternalTools : IExternalTools
    {
        public void OnMainThread(Action action) =>
            Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(action);
    }

    private const string PulsarRepo = "SpaceGT/Pulsar";
    private const string OldLauncher = "SpaceEngineers2.dll";
    private const string StatsServer = "https://pluginstats2.ferenczi.eu";

    static void Main(string[] args)
    {
        string baseDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string libraryDir = Path.Combine(baseDir, "Libraries", "Modern");
        string runtimeDir = RuntimeEnvironment.GetRuntimeDirectory();

        AppDomain.CurrentDomain.AssemblyResolve += AssemblyResolver([libraryDir, runtimeDir]);

        PulsarMain(args);
    }

    private static void PulsarMain(string[] args)
    {
        Assembly currentAssembly = Assembly.GetExecutingAssembly();
        string baseDir = Path.GetDirectoryName(currentAssembly.Location);
        Parser.Initialize(UiTest.StripArgs(args), false);

        string guiPath = Path.Combine(
            baseDir,
            "Libraries",
            "Interface",
            "Interface" + Tools.ExecutableExtension
        );

        using InterfaceClient interfaceClient = new(guiPath);
        Tools.EarlyInit(interfaceClient);
        if (UiTest.Run(args))
            return;

        if (SharedLauncher.IsOtherPulsarRunning())
        {
            string message = "Pulsar is already running!";
            Tools.ShowMessageBox(message, PromptButtons.Ok, PromptIcon.Error);
            return;
        }

        if (Flags.Current.ExternalDebug)
            Debugger.Launch();

        SetupCoreData(baseDir);
        Updater updater = TryUpdate(baseDir);
        SetupGameData(updater);
        CheckCanStart();
        SetupSteam();
        SetupPlugins(baseDir);
        SetupGame(args);
    }

    private static void SetupCoreData(string baseDir)
    {
        Environment.CurrentDirectory = baseDir;

        var asmName = Assembly.GetExecutingAssembly().GetName();
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string dataDir = Flags.Current.UseHome ? Path.Combine(appData, "Pulsar") : baseDir;
        string pulsarDir = Path.Combine(dataDir, "Modern");

        LogFile.Init(pulsarDir);
        LogFile.WriteLine($"Starting Pulsar v{asmName.Version.ToString(3)}");
        LogFile.WriteLine($"Flavour: {asmName.Name}");
        LogFile.WriteLine($"Platform: {Tools.Platform}");
        LogFile.WriteLine($"Runtime: {Tools.Runtime}");

        Parser.LogChanged();

        if (Flags.Current.SplashType == SplashType.Pulsar)
            SplashManager.Instance = new SplashManager();

        SplashManager.Instance?.SetTitle("Pulsar");
        SplashManager.Instance?.SetText("Starting Pulsar...");

        ConfigManager.EarlyInit(pulsarDir);
    }

    private static Updater TryUpdate(string baseDir)
    {
        Updater updater = new(PulsarRepo);
        updater.TryUpdate();

        string checkSum = null;
        string checkFile = Path.Combine(baseDir, "checksum.txt");
        string libraryDir = Path.Combine(baseDir, "Libraries");

        if (Flags.Current.MakeCheckFile)
        {
            UTF8Encoding encoding = new();
            checkSum = Tools.GetFolderHash(libraryDir);
            File.WriteAllText(checkFile, checkSum, encoding);
        }
        else if (File.Exists(checkFile))
            checkSum = File.ReadAllText(checkFile);

        if (checkSum is not null && Tools.GetFolderHash(libraryDir) != checkSum)
            updater.ShowBitrotPrompt();

        return updater;
    }

    private static void SetupGameData(Updater updater)
    {
        string game2Dir = Folder.GetGame2();
        if (game2Dir is null)
        {
            string message =
                $"{OldLauncher} not found!\nYou can specify a custom location with \"-game2\"";
            Tools.ShowMessageBox(message, PromptButtons.Ok, PromptIcon.Error);
            Environment.Exit(1);
        }

        Game.DetectSteamId(game2Dir);
        string modDir = Path.Combine(
            game2Dir,
            "..",
            "..",
            "..",
            "workshop",
            "content",
            Game.SteamId.ToString()
        );

        Version se2Version = Game.GetGameVersion(game2Dir);
        if (se2Version is null) // Prevent NRE from Keen updates
            updater.ShowBitrotPrompt();

        RemoteHubConfig[] defaultHubs =
        [
            new RemoteHubConfig()
            {
                Name = "PluginHub",
                Repo = "StarCpt/PluginHub-SE2",
                Branch = "main",
                Enabled = true,
                Hash = null,
                LastCheck = null,
                Trusted = true,
            },
        ];

        ConfigManager.Init(game2Dir, modDir, se2Version, defaultHubs);

        CoreConfig coreConfig = ConfigManager.Instance.Core;
        Version oldSe2Version = coreConfig.GameVersion;
        if (se2Version != oldSe2Version)
        {
            if (oldSe2Version is not null)
                Updater.GameUpdatePrompt(oldSe2Version, se2Version, 4);

            coreConfig.GameVersion = se2Version;
            coreConfig.Save();
        }
    }

    private static void CheckCanStart()
    {
        string game2Dir = ConfigManager.Instance.GameDir;
        string originalLoaderPath = Path.Combine(game2Dir, OldLauncher);
        var launcher = new SharedLauncher(originalLoaderPath);

        if (!launcher.CanStart())
            Environment.Exit(1);
    }

    private static void SetupSteam()
    {
        SplashManager.Instance?.SetText("Starting Steam...");
        Steam.Init(Game.SteamId);
    }

    private static void SetupPlugins(string baseDir)
    {
        SplashManager.Instance?.SetText("Getting Plugins...");

        var asmName = Assembly.GetExecutingAssembly().GetName();
        string dependencyDir = Path.Combine(baseDir, "Libraries", asmName.Name);
        string compilerPath = Path.Combine(
            baseDir,
            "Libraries",
            "Compiler",
            "Compiler" + Tools.ExecutableExtension
        );

        string pulsarDir = ConfigManager.Instance.PulsarDir;
        string game2Dir = ConfigManager.Instance.GameDir;

        string[] runtimeDirs = CompilerFactory.GetRuntimeDirectories();

        using (
            CompilerFactory compiler = new(
                compilerPath,
                [.. References.GetReferences(game2Dir)],
                [.. runtimeDirs, game2Dir, dependencyDir],
                LogFile.FilePath,
                [.. Tools.GetCompilationSymbols(trusted: true)]
            )
        )
        {
            Tools.Init(new ExternalTools(), compiler);
            SharedLoader.Instance = new SharedLoader(StatsServer, GetCorePlugins());
        }

        Preloader preloader = new(SharedLoader.Instance.Plugins.Select(x => x.Value));
        if (preloader.HasPatches)
        {
            SplashManager.Instance?.SetText("Applying Preloaders...");
            string preloadDir = Path.Combine(pulsarDir, "Preloader");

            preloader.PreHooks();
            preloader.Patch(game2Dir, preloadDir);
            SetupGameResolver();
            preloader.PostHooks();
        }
        else
            SetupGameResolver();
    }

    private static string[] GetCorePlugins()
    {
        string game2Dir = ConfigManager.Instance.GameDir;

        // Recompiled SpaceEngineers builds have built-in compatibility
        // Official Keen releases have net48 config files for some reason.
        if (!Tools.GetFiles(game2Dir, ["*.config"], []).Any())
            return [];

        return Tools.IsWindows() ? [] : ["linux-compat"];
    }

    private static void SetupGameResolver()
    {
        string game2Dir = ConfigManager.Instance.GameDir;
        AppDomain.CurrentDomain.AssemblyResolve += AssemblyResolver([game2Dir]);
    }

    private static ResolveEventHandler AssemblyResolver(string[] probeDirs)
    {
        return (sender, args) =>
        {
            string targetName = new AssemblyName(args.Name).Name;

            foreach (string probeDir in probeDirs)
            {
                string targetPath = Path.Combine(probeDir, targetName);

                if (File.Exists(targetPath + ".dll"))
                    return Assembly.LoadFrom(targetPath + ".dll");

                if (File.Exists(targetPath + ".exe"))
                    return Assembly.LoadFrom(targetPath + ".exe");
            }

            return null;
        };
    }

    private static void SetupGame(string[] args)
    {
        string game2Dir = ConfigManager.Instance.GameDir;
        string originalLoaderPath = Path.Combine(game2Dir, OldLauncher);

        LogFile.GameLog = new GameLog();

        Game.SetMainAssembly(originalLoaderPath, ref args);
        Game.InitDiscord();

        string assemblyName = Assembly.GetExecutingAssembly().GetName().Name;
        new Harmony(assemblyName + ".Early").PatchCategory("Early");
        Progress.Start(assemblyName + ".Progress");

        Game.RegisterPlugin(typeof(PluginLoader));

        SplashManager.Instance?.SetText("Launching Space Engineers 2...");
        SplashManager.Instance?.SetBarValue(0);
        Game.StartSpaceEngineers2(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        AppDomain.CurrentDomain.AssemblyResolve += AssemblyResolver([Folder.GetGame2()]);

        return AppBuilder.Configure<App>().UsePlatformDetect().UseReactiveUI();
    }
}
