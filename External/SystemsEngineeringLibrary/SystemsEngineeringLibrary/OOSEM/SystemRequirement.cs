using System;
using System.Collections.Generic;
using System.Data;
using Mathematics;
using CAD;
using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    // Shared requirement enumerations are declared in DWM_SE_Requirement.cs.
    /// <summary>
    /// Represents a system-level requirement that may reference design or planning documents.
    /// </summary>
    public class SystemRequirement
    {
        // -----------------------------
        // Identification
        // -----------------------------
        public string? ID { get; private set; }
        public string? Title { get; private set; }

        // Associated Source Document
        public RequirementsDocument? SourceDocument { get; set; }

        // -----------------------------
        // Constructors
        // -----------------------------
        public SystemRequirement()
        {
            // Default constructor
        }

        public SystemRequirement(string? id, string? title = null, RequirementsDocument? sourceDocument = null)
        {
            ID = id;
            Title = title;
            SourceDocument = sourceDocument;
        }

        // -----------------------------
        // Accessors (explicit getters if you prefer)
        // -----------------------------
        public string? GetID() => ID;
        public string? GetTitle() => Title;

        // -----------------------------
        // Validation helpers
        // -----------------------------
        /// <summary>
        /// Checks whether this requirement is valid.
        /// </summary>
        public bool IsValid(out string? reason)
        {
            if (string.IsNullOrWhiteSpace(ID) && string.IsNullOrWhiteSpace(Title))
            {
                reason = "System requirement must have an ID or Title.";
                return false;
            }

            reason = null;
            return true;
        }
    }
}
