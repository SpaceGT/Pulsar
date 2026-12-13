using Keen.VRage.UI.Screens;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.ProfilesScreen
{
    internal class ProfileViewModel(Profile profile) : AttachedViewModel
    {
        public readonly Profile Profile = profile;

        public string Name => Profile.Name;
        public string Description => Profile.GetDescription();
    }
}
