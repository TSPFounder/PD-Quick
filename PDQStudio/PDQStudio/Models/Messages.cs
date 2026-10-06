// Messages.cs
// CommunityToolkit.Mvvm messenger messages for cross-ViewModel communication.

namespace PDQStudio.Models
{
    public sealed class RemoveWorldMessage
    {
        public WorldProject World { get; }
        public RemoveWorldMessage(WorldProject world) => World = world;
    }

    public sealed class RenameWorldMessage
    {
        public WorldProject World { get; }
        public RenameWorldMessage(WorldProject world) => World = world;
    }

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
