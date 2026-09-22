// Messages.cs
// CommunityToolkit.Mvvm messenger messages for cross-ViewModel communication.

namespace PDQStudio.Models
{
    public sealed class OpenWizardMessage { }

    public sealed class OpenWorldMessage
    {
        public WorldProject World { get; }
        public OpenWorldMessage(WorldProject world) => World = world;
    }

    public sealed class WorldCreatedMessage
    {
        public WorldProject World { get; }
        public WorldCreatedMessage(WorldProject world) => World = world;
    }
}
