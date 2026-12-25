using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using Pulsar.Modern.Components;
using Pulsar.Shared;

namespace Pulsar.Modern.Loader;

internal static class LoaderTools
{
    private const string ContinueArg = "-continue";
    private const string DebugArg = "-debug";

    public static void AskToRestart()
    {
        PulsarGameLifecycleComponent.Instance.AskToRestart();
    }

    [SuppressMessage("Interoperability", "CA1416", Justification = "Handled by SE Linux port")]
    private static void AskSave(Action afterMenu)
    {
        LogFile.Dispose();
    }

    internal static void Unload()
    {
        LogFile.Dispose();
    }

    internal static void Restart(bool autoRejoin = false, bool? debugger = null)
    {
        Shared.Launcher.ReleaseInstanceLock();
        Launcher.Game.DiscordRpc?.Dispose();
        Start(autoRejoin, debugger ?? Debugger.IsAttached);
        Process.GetCurrentProcess().Kill();
    }

    private static void Start(bool autoRejoin, bool debugger)
    {
        string fileName = Process.GetCurrentProcess().MainModule.FileName;
        List<string> args = Shared.Tools.GetRestartArgs(fileName);

        args.Remove(ContinueArg);
        if (autoRejoin)
            args.Add(ContinueArg);

        args.Remove(DebugArg);
        if (debugger)
            args.Add(DebugArg);

        ProcessStartInfo startInfo = new(
            fileName: fileName,
            arguments: string.Join(" ", args.Select(a => $"\"{a}\""))
        );

        Process.Start(startInfo);
    }
}
