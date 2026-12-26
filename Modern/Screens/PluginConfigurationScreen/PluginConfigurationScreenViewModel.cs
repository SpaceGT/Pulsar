using System;
using System.Collections.Generic;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Pulsar.Modern.Loader;
using Pulsar.Shared;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.PluginConfigurationScreen;

internal class PluginConfigurationScreenViewModel : ScreenViewModel
{
    public List<PluginViewModel> Plugins { get; } = [];

    public bool NoPlugins => Plugins.Count < 1;

    public PluginConfigurationScreenViewModel(PluginList list, IViewModelFactory factory)
        : base(factory)
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;

        InitializeInputContext();

        foreach (PluginData plugin in list)
        {
            if (plugin is not ModPlugin modPlugin)
            {
                if (
                    !PluginLoader.Instance.TryGetPluginInstance(
                        plugin.Id,
                        out PluginInstance instance
                    )
                )
                    continue;

                if (instance.HasConfigDialog)
                    Plugins.Add(new PluginViewModel(plugin, null, factory));
            }
        }

        Plugins.Sort(ComparePluginsByName);
    }

    public void Cancel() => SignalWantsClose();

    private int ComparePluginsByName(PluginViewModel x, PluginViewModel y)
    {
        return x.FriendlyName.CompareTo(y.FriendlyName, StringComparison.OrdinalIgnoreCase);
    }
}

