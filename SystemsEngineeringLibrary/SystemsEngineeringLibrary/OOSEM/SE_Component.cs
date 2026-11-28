#nullable enable
using System.Collections.Generic;
using CAD;

namespace SE_Library
{
    /// <summary>
    /// Engineering identity and associations for a component owned by a system.
    /// A component is distinct from its CAD representation and from a system aggregate.
    /// Structural subclasses supply their own physical properties.
    /// </summary>
    public class SE_Component
    {
        public string? ID { get; set; }
        public string? Name { get; set; }
        public string? Version { get; set; }
        public string? Description { get; set; }

        /// <summary>The system that owns this engineering component.</summary>
        public SE_System? MySystem { get; set; }

        /// <summary>Structural representation; retaining this name supports existing JSON.</summary>
        public CAD_Model MyCAD_Model { get; set; } = new();

        /// <summary>Concrete library model for a component created from an independent library class.</summary>
        public ComponentLibraryModel? LibraryModel { get; set; }

        public SE_Feature? CurrentFeature { get; set; }
        public List<SE_Feature> Features { get; } = new();

        public List<SystemRequirement> Requirements { get; } = new();
        public List<SE_Interface> Interfaces { get; } = new();
        public List<CAD_Parameter> Parameters { get; } = new();
        public List<SE_Test> Tests { get; } = new();
    }

    public sealed record ComponentLibraryModel(string Library, string TypeName, string DataJson);
}
