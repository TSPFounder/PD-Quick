// SysML_Requirement.cs
// SysML Requirement element — a first-class named element in a requirements diagram.
// Distinct from SysML_RequirementsBlock (which is a block-shaped node on a diagram).
// This class represents the lightweight requirement element that participates in
// DeriveReqt / Satisfy / Verify / Refine / Trace / Copy relationships.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    // ─── Relationship types ───────────────────────────────────────────────────

    /// <summary>Type of relationship between two SysML requirements.</summary>
    public enum RequirementRelationshipType
    {
        DeriveReqt,
        Refine,
        Trace,
        Copy,
        Satisfy,
        Verify
    }

    // ─── SysML_RequirementRelationship ────────────────────────────────────────

    /// <summary>A directed relationship between two SysML requirements (or between a requirement and another element).</summary>
    public class SysML_RequirementRelationship
    {
        public SysML_RequirementRelationship(RequirementRelationshipType type,
            SysML_Requirement client, SysML_Requirement supplier)
        {
            Type = type;
            Client = client ?? throw new ArgumentNullException(nameof(client));
            Supplier = supplier ?? throw new ArgumentNullException(nameof(supplier));
        }

        public RequirementRelationshipType Type { get; }
        public SysML_Requirement Client { get; }
        public SysML_Requirement Supplier { get; }

        public override string ToString() => $"«{Type}» {Client.Name} → {Supplier.Name}";
    }

    // ─── SysML_Requirement ────────────────────────────────────────────────────

    /// <summary>
    /// A SysML requirement element, identified by ID and free-text requirement text.
    /// Participates in DeriveReqt, Satisfy, Verify, Refine, Trace, and Copy relationships.
    /// Used as the typed element inside Umodel_Requirements_Diagram.
    /// </summary>
    public class SysML_Requirement : SysML_NamedElement
    {
        // MATLAB-compatible explicit overloads — no optional params, no nullable types.

        /// <summary>Create a requirement with ID, name, and text (no description).</summary>
        public SysML_Requirement(string requirementId, string name, string text)
            : this(requirementId, name, text, string.Empty) { }

        /// <summary>Create a requirement with ID, name, text, and description — MATLAB-callable overload.</summary>
        public SysML_Requirement(string requirementId, string name, string text, string description)
            : base(name, string.IsNullOrEmpty(description) ? null : description)
        {
            RequirementId = requirementId ?? throw new ArgumentNullException(nameof(requirementId));
            Text = text ?? throw new ArgumentNullException(nameof(text));
            IsAbstract = false;
        }

        /// <summary>Full constructor for C# internal use.</summary>
        public SysML_Requirement(string requirementId, string name, string text,
            string description, bool isAbstract)
            : base(name, string.IsNullOrEmpty(description) ? null : description)
        {
            RequirementId = requirementId ?? throw new ArgumentNullException(nameof(requirementId));
            Text = text ?? throw new ArgumentNullException(nameof(text));
            IsAbstract = isAbstract;
        }

        /// <summary>Formatted requirement number, e.g. "SYS-001".</summary>
        public string RequirementId { get; set; }

        /// <summary>The shall-text of the requirement.</summary>
        public string Text { get; set; }

        public bool IsAbstract { get; private set; }

        public List<SysML_RequirementRelationship> Relationships { get; } = new();

        // ── Convenience relationship builders ──

        public SysML_RequirementRelationship DeriveFrom(SysML_Requirement parent)
        {
            var rel = new SysML_RequirementRelationship(RequirementRelationshipType.DeriveReqt, this, parent);
            Relationships.Add(rel);
            Touch();
            return rel;
        }

        public SysML_RequirementRelationship TraceTo(SysML_Requirement target)
        {
            var rel = new SysML_RequirementRelationship(RequirementRelationshipType.Trace, this, target);
            Relationships.Add(rel);
            Touch();
            return rel;
        }

        public void MarkAbstract(bool value = true)
        {
            IsAbstract = value;
            Touch();
        }

        public override string ToString() => $"«requirement» [{RequirementId}] {Name}";
    }
}
