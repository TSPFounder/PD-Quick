#nullable enable
using System.Collections.Generic;
using CAD;

namespace SE_Library
{
    /// <summary>An engineering feature associated with a component, CAD features, and a system requirement.</summary>
    public class SE_Feature
    {
        public string? Name { get; set; }
        public string? ID { get; set; }
        public string? Revision { get; set; }
        public string? Description { get; set; }

        public CAD_Feature? CADFeature { get; set; }
        public List<CAD_Feature> CADFeatures { get; } = new();
        public SystemRequirement? Requirement { get; set; }
        public SE_Component? ParentComponent { get; set; }
    }
}
