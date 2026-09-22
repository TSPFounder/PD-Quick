#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Represents a mission goal in “As a / I need / So that” form,
    /// associated with a role and one or more needs.
    /// </summary>
    public class MissionGoal
    {
        // ------------------------------------------------------------
        // Enums
        // ------------------------------------------------------------
        public enum GoalType
        {
            Capability = 0,
            NumericalValue,
            State,
            Other
        }

        // ------------------------------------------------------------
        // Constructor
        // ------------------------------------------------------------
        public MissionGoal()
        {
            
        }

        // ------------------------------------------------------------
        // Identification
        // ------------------------------------------------------------
        /// <summary>
        /// Goal name or short label.
        /// </summary>
        public string? Name { get; set; }

        // ------------------------------------------------------------
        // Data
        // ------------------------------------------------------------

        /// <summary>
        /// Type of goal (capability, numeric target, state, etc.).
        /// </summary>
        public GoalType Type { get; set; }

        /// <summary>
        /// Role in “As a …” (who has this goal).
        /// </summary>
        public Role? MyRole { get; set; }

        
        /// <summary>
        /// Outcome or benefit of achieving this goal (“So that …”).
        /// </summary>
        public string? Outcome { get; set; }

        // ------------------------------------------------------------
        // Debug / Logging
        // ------------------------------------------------------------
        public override string ToString() =>
            $"{nameof(MissionGoal)}: {Name ?? "<unnamed>"} ({Type})";
    }
}
