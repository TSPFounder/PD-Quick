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
    /// A stakeholder is a *Person* with explicit needs, missions, and goals.
    /// Refactored from DWM_Stakeholder → SE_Stakeholder.
    /// </summary>
    public class SE_Stakeholder : Person
    {
        // ------------------------------------------------------------------------
        // Constructors
        // ------------------------------------------------------------------------
        public SE_Stakeholder()
        {
            MyNeeds = new List<NeedsStatement>();
            MyMissions = new List<Mission>();

            // Ensure stakeholder is not flagged as an adversary.
            IsAdversary = false;
        }

        // ------------------------------------------------------------------------
        // Properties
        // ------------------------------------------------------------------------

        /// <summary>
        /// The currently selected need for this stakeholder.
        /// </summary>
        public NeedsStatement? CurrentNeed { get; set; }

        /// <summary>
        /// The list of needs associated with this stakeholder.
        /// </summary>
        public List<NeedsStatement> MyNeeds { get; }

        /// <summary>
        /// The currently active mission associated with this stakeholder.
        /// </summary>
        public Mission? CurrentMission { get; set; }

        /// <summary>
        /// All missions this stakeholder participates in or influences.
        /// </summary>
        public List<Mission> MyMissions { get; } = new();

        
    }
}

