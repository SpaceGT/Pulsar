using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.FolderPickerScreen;

public record FolderEntry(string Name, string Path, bool IsFolder);

// In-game replacement for the OS folder/file pickers, which open behind the game in exclusive fullscreen.
[ViewFor(typeof(FolderPickerScreen))]
internal class FolderPickerScreenViewModel : ScreenViewModel
{
    private readonly string[] patterns;
    private readonly Action<string> onPick;
    private string currentPath;

    public string Title { get; }
    public bool PicksFiles => patterns != null;
    // No callback: just browse a folder, replacing "show in Explorer".
    public bool IsBrowser => onPick == null;
    public bool IsPicker => !IsBrowser;
    public string ListTitle => PicksFiles ? "Folders and files" : "Folders";

    public ObservableCollection<FolderEntry> Entries { get; } = [];

    public string CurrentPath
    {
        get => currentPath;
        private set
        {
            currentPath = value;
            OnPropertyChanged(nameof(CurrentPath));
            OnPropertyChanged(nameof(CanPickFolder));
        }
    }

    public bool CanPickFolder => !PicksFiles && !IsBrowser && currentPath != null;

    // patterns null = pick a folder, otherwise pick a file matching one of them (e.g. "*.dll").
    public FolderPickerScreenViewModel(string title, string startPath, string[] patterns, Action<string> onPick)
    {
        Title = title;
        this.patterns = patterns;
        this.onPick = onPick;
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;
        InitializeInputContext();
        Navigate(Directory.Exists(startPath) ? startPath : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    // null shows the drive list.
    public void Navigate(string path)
    {
        Entries.Clear();
        CurrentPath = path;
        if (path == null)
        {
            foreach (string drive in Directory.GetLogicalDrives())
                Entries.Add(new FolderEntry(drive, drive, true));
            return;
        }

        Entries.Add(new FolderEntry("..", Directory.GetParent(path)?.FullName, true));
        try
        {
            foreach (string dir in Directory.GetDirectories(path).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                if (!new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.Hidden) && !System.IO.Path.GetFileName(dir).StartsWith('.'))
                    Entries.Add(new FolderEntry(System.IO.Path.GetFileName(dir) + System.IO.Path.DirectorySeparatorChar, dir, true));
            if (PicksFiles)
                foreach (string file in patterns.SelectMany(p => Directory.GetFiles(path, p)).Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    Entries.Add(new FolderEntry(System.IO.Path.GetFileName(file), file, false));
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            // Unreadable folders just show as empty, the ".." entry still leads back out.
        }
    }

    // Returns true when the pick is final and the screen should close.
    public bool Open(FolderEntry entry)
    {
        if (entry.IsFolder)
        {
            Navigate(entry.Path);
            return false;
        }
        if (IsBrowser)
            return false;
        onPick(entry.Path);
        return true;
    }

    public void PickCurrentFolder() => onPick(currentPath);
}
