#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using SE_Library;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Documents
{
    /// <summary>
    /// A structured “needs statement” in classic
    /// “As a… I need… so that…” form, optionally tied
    /// to roles, scenarios, and mission requirements.
    /// </summary>
    public class NeedsStatement
    {
        // ---------------------------------------------------------------------
        // Constructors
        // ---------------------------------------------------------------------
        public NeedsStatement()
        {
            AsAStatements = new List<string>();
            INeedStatements = new List<string>();
            SoThatStatements = new List<string>();
            MyRoles = new List<Role>();
           
        }

        // ---------------------------------------------------------------------
        // Identification
        // ---------------------------------------------------------------------

        /// <summary>
        /// Human-readable name for this needs statement.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Unique identifier for this needs statement.
        /// </summary>
        public string? ID { get; set; }

        /// <summary>
        /// Optional description / commentary.
        /// </summary>
        public string? Description { get; set; }

        // ---------------------------------------------------------------------
        // Data
        // ---------------------------------------------------------------------

        /// <summary>
        /// “As a …” clauses (role perspective).
        /// </summary>
        public List<string> AsAStatements { get; }

        /// <summary>
        /// “I need …” clauses (capability or need).
        /// </summary>
        public List<string> INeedStatements { get; }

        /// <summary>
        /// “So that …” clauses (outcome / value).
        /// </summary>
        public List<string> SoThatStatements { get; }

        /// <summary>
        /// Indicates whether the need has been satisfied.
        /// </summary>
        public bool IsSatisfied { get; set; }

        // ---------------------------------------------------------------------
        // Owned & Owning Objects
        // ---------------------------------------------------------------------

        /// <summary>
        /// Roles associated with this need (“As a …”).
        /// </summary>
        public List<Role> MyRoles { get; }

        /// <summary>
        /// The stakeholder who owns this need.
        /// </summary>
        public SE_Stakeholder? Me { get; set; }

        /// <summary>
        /// Mission requirement associated with this need.
        /// </summary>
        public MissionRequirement? AssociatedRequirement { get; set; }        

        // ---------------------------------------------------------------------
        // Methods
        // ---------------------------------------------------------------------

        /// <summary>
        /// Creates a single summarized string in
        /// “As a … I need … so that …” form.
        /// </summary>
        public string CreateNeedsSummary()
        {
            string asPart = JoinClauses(AsAStatements);
            string needPart = JoinClauses(INeedStatements);
            string soThatPart = JoinClauses(SoThatStatements);

            // Preserve original high-level structure while avoiding leading “and”.
            return $"{asPart} {needPart} {soThatPart}".Trim();
        }

        private static string JoinClauses(List<string> clauses)
        {
            if (clauses == null || clauses.Count == 0)
            {
                return string.Empty;
            }

            return string.Join(" and ", clauses);
        }
    }
}

