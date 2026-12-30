using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Pulsar.Protocol.Interface;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Data;
using Steamworks;

namespace Pulsar.Shared;

public static class Steam
{
    private const int SteamTimeout = 60; // seconds
    private const string registryKey = @"SOFTWARE\Valve\Steam";
    private const string registryName = "SteamPath";

    public static bool IsInitialized { get; private set; }

    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int SetEnvLinux(string name, string value, int overwrite);

    public static bool IsSubscribed(ulong id)
    {
        uint state = SteamUGC.GetItemState(new PublishedFileId_t(id));
        return (state & (uint)EItemState.k_EItemStateSubscribed) != 0;
    }

    internal static void SubscribeToItem(ulong id) =>
        SteamUGC.SubscribeItem(new PublishedFileId_t(id));

    internal static ulong GetSteamId() => SteamUser.GetSteamID().m_SteamID;

    internal static void RequestModDetails(IReadOnlyDictionary<ulong, ModPlugin> mods, int maxAge)
    {
        if (!IsInitialized || mods.Count == 0)
            return;

        var ids = mods.Keys.Select(id => new PublishedFileId_t(id)).ToArray();
        var query = SteamUGC.CreateQueryUGCDetailsRequest(ids, (uint)ids.Length);
        if (query == UGCQueryHandle_t.Invalid)
            return;

        void OnCompleted(SteamUGCQueryCompleted_t result, bool failed)
        {
            try
            {
                if (!failed && result.m_eResult == EResult.k_EResultOK)
                    ReadModDetails(mods, result);
            }
            finally
            {
                SteamUGC.ReleaseQueryUGCRequest(query);
            }
        }

        SteamUGC.SetAllowCachedResponse(query, (uint)TimeSpan.FromHours(maxAge).TotalSeconds);
        SteamUGC.SetReturnLongDescription(query, true);
        SteamUGC.SetReturnChildren(query, true);

        var call = SteamUGC.SendQueryUGCRequest(query);
        if (call == SteamAPICall_t.Invalid)
            SteamUGC.ReleaseQueryUGCRequest(query);
        else
            CallResult<SteamUGCQueryCompleted_t>.Create(OnCompleted).Set(call);
    }

    private static void ReadModDetails(
        IReadOnlyDictionary<ulong, ModPlugin> mods,
        SteamUGCQueryCompleted_t result
    )
    {
        Dictionary<CSteamID, List<ModPlugin>> pending = [];
        for (uint i = 0; i < result.m_unNumResultsReturned; i++)
        {
            if (
                !SteamUGC.GetQueryUGCResult(result.m_handle, i, out var item)
                || item.m_eResult != EResult.k_EResultOK
                || !mods.TryGetValue(item.m_nPublishedFileId.m_PublishedFileId, out ModPlugin mod)
            )
                continue;

            string description = item.m_rgchDescription;
            if (!string.IsNullOrWhiteSpace(description))
            {
                mod.Description = description;
                string line = description.TrimStart().Split('\n')[0].TrimEnd();
                mod.Tooltip = line.Length > 120 ? line.Substring(0, 117) + "..." : line;
            }

            uint count = item.m_unNumChildren;
            if (count > 0)
            {
                var children = new PublishedFileId_t[count];
                if (SteamUGC.GetQueryUGCChildren(result.m_handle, i, children, count))
                    mod.Requires = [.. children.Select(id => id.ToString())];
            }

            CSteamID owner = new(item.m_ulSteamIDOwner);
            if (pending.TryGetValue(owner, out List<ModPlugin> plugins))
                plugins.Add(mod);
            else if (SteamFriends.RequestUserInformation(owner, true))
                pending.Add(owner, [mod]);
            else
                SetAuthor(mod, owner);
        }

        Callback<PersonaStateChange_t> personaChanged = null;

        void OnPersonaChanged(PersonaStateChange_t change)
        {
            CSteamID owner = new(change.m_ulSteamID);
            if (!pending.TryGetValue(owner, out List<ModPlugin> plugins))
                return;

            foreach (ModPlugin mod in plugins)
                SetAuthor(mod, owner);

            pending.Remove(owner);
            if (pending.Count == 0)
                personaChanged.Dispose();
        }

        if (pending.Count > 0)
            personaChanged = Callback<PersonaStateChange_t>.Create(OnPersonaChanged);
    }

    private static void SetAuthor(ModPlugin mod, CSteamID owner)
    {
        string name = SteamFriends.GetFriendPersonaName(owner);
        if (!string.IsNullOrWhiteSpace(name) && name != "[unknown]")
            mod.Author = name;
    }

    public static void Init(uint steamId)
    {
        string appId = steamId.ToString();
        Environment.SetEnvironmentVariable("SteamAppId", appId);
        if (!Tools.IsWindows()) // Unmanaged Linux assemblies bypass .NET env cache
            SetEnvLinux("SteamAppId", appId, 1);

        if (Flags.Current.LazySteam)
        {
            IsInitialized = SteamAPI.Init();

            if (!IsInitialized)
                LogFile.Warn("Steam is missing or unavailable!");

            return;
        }

        if (!SteamAPI.IsSteamRunning())
        {
            ProcessStartInfo startInfo;
            if (!Tools.IsWindows())
                startInfo = new ProcessStartInfo(
                    "/bin/sh",
                    """
                    -c "exec env -u SteamAppId setsid -f steam -silent </dev/null >/dev/null 2>&1"
                    """
                );
            else if (GetSteamPath() is string path)
                startInfo = new ProcessStartInfo(Path.Combine(path, "steam.exe"), "-silent");
            else
                startInfo = new ProcessStartInfo("steam://open/main") { UseShellExecute = true };

            try
            {
                Process.Start(startInfo)?.Dispose();
            }
            catch (Win32Exception) // This is cross-platform despite the misleading name
            {
                ShowWarning();
                Environment.Exit(1);
            }
        }

        for (int i = 0; i < SteamTimeout; i++)
        {
            if (SteamAPI.IsSteamRunning() && SteamAPI.Init())
            {
                IsInitialized = true;
                return;
            }

            Thread.Sleep(1000);
        }

        ShowWarning();
        Environment.Exit(1);
    }

    public static string GetSteamPath()
    {
        if (!Tools.IsWindows())
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] paths =
            [
                Path.Combine(home, ".steam", "steam"),
                Path.Combine(home, ".steam", "root"),
                Path.Combine(home, ".local", "share", "Steam"),
            ];

            foreach (string steamPath in paths)
                if (Directory.Exists(steamPath))
                    return steamPath;

            return null;
        }

        using var baseKey = RegistryKey.OpenBaseKey(
            RegistryHive.CurrentUser,
            RegistryView.Registry64
        );

        using var key = baseKey.OpenSubKey(registryKey);
        if (key is null)
            return null;

        var path = key.GetValue(registryName) as string;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        return path;
    }

    private static void ShowWarning()
    {
        LogFile.Error("Steam failed to start!");
        string message =
            "Failed to start Steam automatically!\n"
            + "Space Engineers requires a running Steam instance.";
        Tools.ShowMessageBox(message, PromptButtons.Ok, PromptIcon.Error);
    }
}
