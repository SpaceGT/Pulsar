using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using System.Xml.Serialization;
using Pulsar.Protocol.Interface;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Data;

namespace Pulsar.Shared.Config;

public class ProfilesConfig(string folderPath)
{
    private const string currentKey = "Current";
    private readonly XmlSerializer serializer = new(typeof(Profile));
    private readonly Dictionary<string, Profile> profiles = [];

    public Profile Current { get; private set; }
    public IEnumerable<Profile> Profiles => profiles.Values;

    public bool Apply(Profile draft, PluginList list)
    {
        var plugins = list.PluginsById;
        bool changed =
            Current.WorldModsPosition != draft.WorldModsPosition
            || !Current.Mods.SequenceEqual(draft.Mods);

        foreach (string id in Current.GetPluginIDs().Union(draft.GetPluginIDs()))
        {
            Profile.Plugin config = draft.GetPlugin(id);
            if (Current.GetPlugin(id) == config)
                continue;

            changed = true;
            foreach (PluginData plugin in plugins[id])
                plugin.LoadData(config);
        }

        if (!changed)
            return false;

        foreach (Profile.Mod mod in draft.Mods)
            list.SubscribeToItem(mod.Id.ToString());

        Current = draft;
        Save();
        return true;
    }

    public bool Exists(string key) => profiles.ContainsKey(key) || key == currentKey;

    public void Add(Profile profile)
    {
        profiles[profile.Key] = profile;
        Save(profile.Key);
    }

    public void Remove(string key)
    {
        profiles.Remove(key);
        string path = Path.Combine(folderPath, key + ".xml");
        File.Delete(path);
    }

    public void Rename(string key, string newName)
    {
        Profile profile = profiles[key];
        profiles.Remove(key);

        File.Delete(Path.Combine(folderPath, key + ".xml"));

        profile.Name = newName;
        profiles[profile.Key] = profile;

        Save(profile.Key);
    }

    private void Save(string key = null)
    {
        Profile profile = key is null ? Current : profiles[key];

        try
        {
            Directory.CreateDirectory(folderPath);
            string path = Path.Combine(folderPath, profile.Key + ".xml");

            using StringWriter writer = new();
            serializer.Serialize(writer, profile);
            XElement root = XElement.Parse(writer.ToString(), LoadOptions.PreserveWhitespace);

            AddComments(root);
            File.WriteAllText(path, root.ToString(SaveOptions.DisableFormatting));
        }
        catch (Exception e)
        {
            LogFile.Error($"An error occurred while saving profile " + profile.Name + ": " + e);
        }
    }

    private static void AddComments(XElement root)
    {
        if (ConfigManager.Instance?.List?.PluginsById is not { } plugins)
            return;

        foreach (XElement entry in root.Elements().Elements())
        {
            string id = (string)entry.Attribute("Id");
            string name = plugins[id].FirstOrDefault()?.FriendlyName;
            if (string.IsNullOrWhiteSpace(name) || name == "Unknown" || name == id)
                continue;

            name = name.Replace('\r', ' ').Replace('\n', ' ');
            XComment comment = new($" {name} ");
            if (entry.IsEmpty)
                entry.AddAfterSelf(" ", comment);
            else
                entry.AddFirst(" ", comment);
        }
    }

    internal static ProfilesConfig Load(string mainDirectory)
    {
        LogFile.WriteLine("Loading profiles");

        string folderPath = Path.Combine(mainDirectory, "Profiles");
        ProfilesConfig config = new(folderPath);

        if (!Directory.Exists(folderPath))
            Directory.CreateDirectory(folderPath);

        if (config.TryLoadOverride())
            return config;

        config.LoadProfiles();
        config.LoadCurrent();

        return config;
    }

    private bool TryLoadOverride()
    {
        if (Flags.Current.Profile is not string profileArg)
            return false;

        string file = ResolveProfile(profileArg);
        Profile resolved = Deserialize(file);

        if (resolved?.Validate() != true)
        {
            string message = $"The specified profile '{profileArg}' could not be loaded.";
            LogFile.Error(message);
            Tools.ShowMessageBox(message, PromptButtons.Ok, PromptIcon.Error);
            Environment.Exit(1);
        }

        Current = resolved;
        return true;
    }

    private void LoadProfiles()
    {
        foreach (string file in Directory.GetFiles(folderPath))
        {
            string name = Path.GetFileName(file);
            if (name == currentKey + ".xml" || IsBackup(file))
                continue;

            Profile profile = Deserialize(file);

            if (profile?.Validate() == true)
                profiles[profile.Key] = profile;
            else
                LogFile.Error("An error occurred while loading profile " + name);
        }
    }

    private void LoadCurrent()
    {
        string file = Path.Combine(folderPath, currentKey + ".xml");
        Profile current = Deserialize(file);

        if (current?.Validate() == true)
            Current = current;
        else
        {
            Current = new Profile(currentKey);

            if (File.Exists(file))
                BackupProfile(currentKey, file);
            else
                Save();
        }
    }

    private void BackupProfile(string key, string file)
    {
        LogFile.Error($"An error occurred while loading the {key} profile");

        string suffix = ".bak";
        for (int index = 1; File.Exists(file + suffix); index++)
            suffix = $".bak{index}";

        File.Move(file, file + suffix);

        string path = Path.Combine("Profiles", key + ".xml" + suffix);
        string message =
            "The current profile could not be loaded!\n"
            + "The list of enabled plugins has been reset.\n\n"
            + $"The original profile has been saved to {path}";

        Tools.ShowMessageBox(message, PromptButtons.Ok, PromptIcon.Warning);
    }

    private string ResolveProfile(string locator)
    {
        if (Path.IsPathRooted(locator))
            return File.Exists(locator) ? locator : null;

        string file = Path.Combine(folderPath, locator);
        if (File.Exists(file))
            return file;

        foreach (string path in Directory.EnumerateFiles(folderPath))
        {
            if (IsBackup(path))
                continue;

            if (Deserialize(path)?.Name == locator)
                return path;
        }

        return null;
    }

    private static bool IsBackup(string file)
    {
        string extension = Path.GetExtension(file);
        return extension.StartsWith(".bak", StringComparison.OrdinalIgnoreCase)
            && extension.Skip(4).All(char.IsDigit);
    }

    private Profile Deserialize(string file)
    {
        if (!File.Exists(file))
            return null;

        try
        {
            XElement root = XElement.Load(file);
            if (root.Element("Mods") is null)
                return null;

            if (root.Element("Plugins") is not null)
            {
                using XmlReader reader = root.CreateReader();
                return (Profile)serializer.Deserialize(reader);
            }

            return ReadLegacyProfile(root);
        }
        catch (XmlException) { }
        catch (InvalidOperationException) { }
        catch (FormatException) { }

        return null;
    }

    private static Profile ReadLegacyProfile(XElement root)
    {
        XNamespace xsi = XmlSchema.InstanceNamespace;
        if (root.Name != "Profile" || (bool?)root.Attribute(xsi + "nil") == true)
            return null;

        Profile profile = new((string)root.Element("Name"));
        foreach (XElement mod in root.Element("Mods").Elements("unsignedLong"))
        {
            if (!ulong.TryParse(mod.Value, out ulong id))
                throw new FormatException();

            profile.Mods.Add(new() { Id = id });
        }

        profile.Mods = [.. profile.Mods.Distinct()];

        IEnumerable<XElement> Entries(string name) =>
            (root.Element(name) ?? throw new FormatException()).Elements();

        foreach (XElement entry in Entries("GitHub"))
        {
            Profile.Plugin config = profile.AddPlugin((string)entry.Element("Id"));
            config.SelectedVersion = (string)entry.Element("SelectedVersion");
        }

        foreach (XElement entry in Entries("DevFolder"))
        {
            Profile.Plugin config = profile.AddPlugin((string)entry.Element("Id"));
            config.DebugBuild = (bool?)entry.Element("DebugBuild") ?? true;
        }

        foreach (XElement entry in Entries("Local"))
            profile.AddPlugin(entry.Value);

        return profile;
    }
}
