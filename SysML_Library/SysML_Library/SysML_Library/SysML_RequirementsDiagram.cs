// SysML_RequirementsDiagram.cs
// Typed requirements diagram — holds SysML_Requirement elements and their relationships.
// Corresponds to DiagramTypeEnum.Requirements in SysML_Diagram.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    /// <summary>
    /// A SysML Requirements Diagram.
    /// Contains typed lists of requirements and the relationships between them
    /// (DeriveReqt, Satisfy, Verify, Refine, Trace, Copy).
    /// </summary>
    public class SysML_RequirementsDiagram : SysML_Diagram
    {
        // MATLAB-compatible explicit overloads.

        /// <summary>Create a requirements diagram with name only.</summary>
        public SysML_RequirementsDiagram(string name)
        {
            Configure(name, DiagramTypeEnum.Requirements);
        }

        /// <summary>Create a requirements diagram with name and item ID — MATLAB-callable overload.</summary>
        public SysML_RequirementsDiagram(string name, string itemId)
        {
            Configure(name, DiagramTypeEnum.Requirements);
            ItemId = string.IsNullOrEmpty(itemId) ? null : itemId;
        }

        /// <summary>DWM item GUID that owns this diagram.</summary>
        public string? ItemId { get; set; }

        public List<SysML_Requirement> Requirements { get; } = new();
        public List<SysML_RequirementRelationship> Relationships { get; } = new();

        // ── Typed add helpers ─────────────────────────────────────────────────

        public SysML_Requirement AddRequirement(string requirementId, string name, string text,
            string? description = null)
        {
            var req = new SysML_Requirement(requirementId, name, text, description ?? string.Empty);
            Requirements.Add(req);
            return req;
        }

        public SysML_RequirementRelationship AddRelationship(
            RequirementRelationshipType type,
            SysML_Requirement client,
            SysML_Requirement supplier)
        {
            var rel = new SysML_RequirementRelationship(type, client, supplier);
            Relationships.Add(rel);
            return rel;
        }

        /// <summary>
        /// Add a DeriveReqt relationship (child derived from parent requirement).
        /// </summary>
        public SysML_RequirementRelationship DeriveRequirement(
            SysML_Requirement child, SysML_Requirement parent)
            => AddRelationship(RequirementRelationshipType.DeriveReqt, child, parent);
    }
}
