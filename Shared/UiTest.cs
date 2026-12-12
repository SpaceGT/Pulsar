using System;
using System.Linq;
using System.Threading;
using Pulsar.Shared.Splash;

namespace Pulsar.Shared;

// Pass !test1..!test7 (or !testall) to pop up a window and quit, no game launch.
public static class UiTest
{
    private const string Prefix = "!test";

    public static string[] StripArgs(string[] args) => [.. args.Where(arg => !arg.StartsWith("!"))];

    public static bool Run(string[] args)
    {
        string[] tests = [.. args.Where(arg => arg.StartsWith(Prefix)).Select(arg => arg.Substring(Prefix.Length))];
        if (tests.Length == 0)
            return false;

        if (tests.Contains("all"))
            tests = [.. Enumerable.Range(1, 7).Select(i => i.ToString())];

        foreach (string test in tests)
            Show(test);
        return true;
    }

    private static void Show(string test)
    {
        switch (test)
        {
            case "1":
                Loader.ShowConsentPrompt();
                break;
            case "2":
                ShowSplash();
                break;
            case "3":
                Tools.ShowCrashPrompt("Space Engineers");
                break;
            case "4":
                Updater.ShowUpdatePrompt(new Version(1, 0, 0), new Version(1, 1, 0));
                break;
            case "5":
                Updater.ShowUpdateError();
                break;
            case "6":
                Loader.ShowSafeModePrompt();
                break;
            case "7":
                // Picking No exits Pulsar, same as the real thing.
                Updater.GameUpdatePrompt(new Version(1, 205, 0), new Version(1, 206, 0), 3);
                break;
            default:
                LogFile.Warn($"Unknown UI test: {Prefix}{test}");
                break;
        }
    }

    private static void ShowSplash()
    {
        SplashManager splash = new();
        splash.SetTitle("Pulsar");
        // SetText resets the bar, so only set it once.
        splash.SetText("Instantiating plugins...");
        for (int i = 0; i <= 100; i++)
        {
            splash.SetBarValue(i / 100f);
            Thread.Sleep(40);
        }
        Thread.Sleep(1000);
        splash.Delete();
    }
}
