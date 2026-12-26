using System;
using System.Collections.ObjectModel;
using System.Linq;
using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.Game2.Client.UI.Library.Dialogs.TextInputDialog;
using Keen.Game2.Client.UI.Library.Dialogs.TwoOptionsDialog;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.UI;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Keen.Game2.Client.UI.Library;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.ProfilesScreen;

internal partial class ProfilesScreenViewModel : ScreenViewModel
{
    public ObservableCollection<ProfileViewModel> Profiles { get; private set; } = [];

    [Notify]
    [NotifyAlso(nameof(HasSelectedProfile))]
    [NotifyAlso(nameof(NewOrUpdateButtonText))]
    private ProfileViewModel _selectedProfile;

    public bool HasSelectedProfile => SelectedProfile is not null;

    public string NewOrUpdateButtonText => HasSelectedProfile ? "Update" : "New";

    private readonly Profile draft;
    [Service]
    private readonly SharedUIComponent _sharedUI;
    private readonly ProfilesConfig profilesConfig = ConfigManager.Instance?.Profiles;

    private event Action<Profile> onDraftChange;

    private readonly TwoOptionsDialogDefinition renameProfileDialogDef = new()
    {
        SelectedOption = TwoOptionsDialogSelectedOption.Confirm,
        ConfirmOption = ScreenTools.GetKeyFromString("Ok"),
        CancelOption = ScreenTools.GetKeyFromString("Cancel"),
        Title = ScreenTools.GetKeyFromString("Enter Profile Name"),
        Content = ScreenTools.GetKeyFromString("Please enter a name for the profile."),
    };

    public ProfilesScreenViewModel(
        Profile draft,
        Action<Profile> onDraftChange,
        IViewModelFactory factory
    )
        : base(factory)
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;

        this.draft = draft;
        this.onDraftChange = onDraftChange;

        RefreshProfileList();

        InitializeInputContext();
    }

    public void Cancel() => SignalWantsClose();

    public void CreateOrUpdateProfile()
    {
        if (SelectedProfile is null)
            CreateProfile();
        else
            UpdateProfile();
    }

    public void LoadAndClose()
    {
        if (SelectedProfile is null)
            return;

        LoadProfile();
        SignalWantsClose();
    }

    public void LoadProfile()
    {
        if (SelectedProfile is null)
            return;

        Profile newDraft = Tools.DeepCopy(SelectedProfile.Profile);
        onDraftChange(newDraft);
    }

    public void CreateProfile()
    {
        _sharedUI.ShowDialog(
                new TextInputDialogViewModel(renameProfileDialogDef, string.Empty)
                {
                    ConfirmAction = delegate(string text)
                    {
                        if (string.IsNullOrWhiteSpace(text))
                            return;

                        Profile newProfile = Tools.DeepCopy(draft);
                        newProfile.Name = text;

                        if (profilesConfig.Exists(newProfile.Key))
                        {
                            ShowDuplicateWarning(text);
                            return;
                        }

                        profilesConfig.Add(newProfile);

                        SelectedProfile = null;

                        RefreshProfileList();
                    },
                }
            );
    }

    public void UpdateProfile()
    {
        Profile newProfile = Tools.DeepCopy(draft);
        newProfile.Name = SelectedProfile.Name;

        profilesConfig.Remove(SelectedProfile.Profile.Key);
        profilesConfig.Add(newProfile);

        RefreshProfileList();

        SelectedProfile = Profiles.First(x => x.Name == newProfile.Name);
    }

    public void RenameProfile()
    {
        if (SelectedProfile is null)
            return;
        _sharedUI.ShowDialog(
                new TextInputDialogViewModel(renameProfileDialogDef, string.Empty)
                {
                    ConfirmAction = delegate(string text)
                    {
                        if (profilesConfig.Exists(Tools.CleanFileName(text)))
                        {
                            ShowDuplicateWarning(text);
                            return;
                        }

                        profilesConfig.Rename(SelectedProfile.Profile.Key, text);

                        RefreshProfileList();

                        SelectedProfile = Profiles.First(x => x.Name == text);
                    },
                }
            );
    }

    public void DeleteProfile()
    {
        if (SelectedProfile is null)
            return;
        var definition = ScreenTools.GetDefaultYesNoDialog();
        definition.Title = ScreenTools.GetKeyFromString("Delete Profile");
        definition.Content = ScreenTools.GetKeyFromString(
            $"Are you sure you want to delete \"{SelectedProfile.Name}\"?"
        );

        _sharedUI.ShowDialog(
                new TwoOptionsDialogViewModel(definition)
                {
                    ConfirmAction = () =>
                    {
                        profilesConfig.Remove(SelectedProfile.Profile.Key);

                        SelectedProfile = null;

                        RefreshProfileList();
                    },
                }
            );
    }

    private void RefreshProfileList()
    {
        Profiles.Clear();

        foreach (Profile profile in profilesConfig.Profiles)
        {
            Profiles.Add(new ProfileViewModel(profile));
        }
    }

    private void ShowDuplicateWarning(string name)
    {
        var definition = ScreenTools.GetDefaultOkDialog();
        definition.Title = ScreenTools.GetKeyFromString("Duplicate Profile");
        definition.Content = ScreenTools.GetKeyFromString(
            $"A profile called {name} already exists!\n" + "Please enter a different name."
        );
        definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

        _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
    }
}

