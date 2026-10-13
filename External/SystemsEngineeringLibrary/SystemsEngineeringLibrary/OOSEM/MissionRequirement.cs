#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;

using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Represents a top-level mission requirement that can reference an authored MRD (Word),
    /// a WBS workbook (Excel), and any number of associated system requirements.
    /// </summary>
    public class MissionRequirement : Requirement
    {
        // -----------------------------
        // Fields
        // -----------------------------
        private string? _id;
        private string? _title;
        private readonly List<SystemRequirement> _associatedSystemRequirements = new();

        // -----------------------------
        // Construction
        // -----------------------------
        public MissionRequirement() { }

        public MissionRequirement(string? id, string? title = null, RequirementsDocument? sourceDocument = null)
        {
            _id = id;
            _title = title;
            SourceDocument = sourceDocument;
        }

        // -----------------------------
        // Properties
        // -----------------------------
        public string? ID
        {
            get => _id;
            protected set => _id = value;
        }

        public string? Title
        {
            get => _title;
            protected set => _title = value;
        }

        // Associated Source Document
        public RequirementsDocument? SourceDocument { get; set; }

        // Explicit getter methods (optional convenience)
        public string? GetID() => _id;
        public string? GetTitle() => _title;

        // -----------------------------
        // Associations
        // -----------------------------
        public IReadOnlyList<SystemRequirement> AssociatedSystemRequirements => _associatedSystemRequirements;

        /// <summary>Adds a system requirement association if not already present.</summary>
        public void AddSystemRequirement(SystemRequirement requirement)
        {
            if (requirement is null)
                throw new ArgumentNullException(nameof(requirement));
            if (!_associatedSystemRequirements.Contains(requirement))
                _associatedSystemRequirements.Add(requirement);
        }

        /// <summary>Removes a system requirement association.</summary>
        public bool RemoveSystemRequirement(SystemRequirement requirement) =>
            requirement is not null && _associatedSystemRequirements.Remove(requirement);

        /// <summary>Clears all associated system requirements.</summary>
        public void ClearSystemRequirements() => _associatedSystemRequirements.Clear();

        // -----------------------------
        // Validation
        // -----------------------------
        /// <summary>
        /// Basic sanity check for this mission requirement.
        /// Returns true if minimally populated (has ID or Title).
        /// </summary>
        public new bool IsValid(out string? reason)
        {
            if (string.IsNullOrWhiteSpace(_id) && string.IsNullOrWhiteSpace(_title))
            {
                reason = "Mission requirement must have an ID or Title.";
                return false;
            }

            reason = null;
            return true;
        }
    }
}

