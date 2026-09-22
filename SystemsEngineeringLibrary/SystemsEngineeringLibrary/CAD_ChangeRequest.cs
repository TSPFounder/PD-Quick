#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;

using SE_Library;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Documents
{
    /// <summary>
    /// Represents a CAD change request document and its associated impacts & requirements.
    /// Refactored from <c>CAD_ChangeRequest : DWM_Document</c> to use <see cref="SE_Document"/>.
    /// </summary>
    public class CAD_ChangeRequest : SE_Document
    {
        // --------------------------------------------------------------------
        // Enums
        // --------------------------------------------------------------------

        public enum Status
        {
            Proposed = 0,
            Active,
            Resolved,
            Closed
        }

        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------

        public CAD_ChangeRequest()
        {
            Impacts = new List<string>();
            MyAffectedRequirements = new List<SystemRequirement>();
        }

        // --------------------------------------------------------------------
        // Properties
        // --------------------------------------------------------------------

        // ---------------- Identification ----------------
        // (Identification fields such as Title/Revision come from SE_Document)

        // ---------------- Status & justification ----------------

        /// <summary>
        /// Current workflow status of this change request.
        /// </summary>
        public Status MyStatus { get; set; }

        /// <summary>
        /// Justification for this change.
        /// </summary>
        public string? Justification { get; set; }

        // ---------------- Impact descriptions ----------------

        /// <summary>
        /// Narrative of impact on system / software architecture.
        /// </summary>
        public string? ArchitectureImpact { get; set; }

        /// <summary>
        /// Narrative of impact on user experience.
        /// </summary>
        public string? UserExperience { get; set; }

        /// <summary>
        /// Narrative of impact on testing activities.
        /// </summary>
        public string? TestImpact { get; set; }

        /// <summary>
        /// Narrative of impact on requirements.
        /// </summary>
        public string? Requirements { get; set; }

        /// <summary>
        /// Additional or summarized impacts (free-form list).
        /// </summary>
        public List<string> Impacts { get; }

        // ---------------- Owned & owning objects ----------------

        /// <summary>
        /// The primary document (spec, design description, etc.) affected by this request.
        /// </summary>
        public SE_Document? MyDoc { get; set; }

        /// <summary>
        /// The currently selected affected requirement.
        /// </summary>
        public SystemRequirement? CurrentAffectedRequirement { get; set; }

        /// <summary>
        /// All requirements impacted by this change request.
        /// </summary>
        public List<SystemRequirement> MyAffectedRequirements { get; }
    }
}

