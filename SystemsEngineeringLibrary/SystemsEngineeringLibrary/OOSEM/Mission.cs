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
    /// Represents a mission with stakeholders, goals, requirements, systems, and metrics.
    /// </summary>
    public class Mission
    {
        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------
        public Mission()
        {
            
            // Mission objects
            Elements = new List<MissionElement>();
            Goals = new List<MissionGoal>();

            
            // Requirements & metrics
            MissionRequirements = new List<MissionRequirement>();
           
        }

        // --------------------------------------------------------------------
        // Identification
        // --------------------------------------------------------------------

        /// <summary>
        /// Unique mission identifier.
        /// </summary>
        public string MissionID { get; set; } = string.Empty;

        /// <summary>
        /// Human-readable mission name.
        /// </summary>
        public string MissionName { get; set; } = string.Empty;

        /// <summary>
        /// Short mission description.
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Narrative description of the mission.
        /// </summary>
        public string Narrative { get; set; } = string.Empty;

        /// <summary>
        /// Overall mission theme.
        /// </summary>
        public string Theme { get; set; } = string.Empty;
        public FlightPlan? FlightPlan { get; set; }

        // --------------------------------------------------------------------
        // People
        // --------------------------------------------------------------------

        

        // --------------------------------------------------------------------
        // Project
        // --------------------------------------------------------------------

        

        // --------------------------------------------------------------------
        // Requirements & Metrics
        // --------------------------------------------------------------------

        /// <summary>
        /// Currently selected mission requirement.
        /// </summary>
        public MissionRequirement? CurrentMissionRequirement { get; set; }

        /// <summary>
        /// All mission requirements.
        /// </summary>
        public List<MissionRequirement> MissionRequirements { get; }

        

        // --------------------------------------------------------------------
        // Mission Elements & Goals
        // --------------------------------------------------------------------

        /// <summary>
        /// Current mission element in focus.
        /// </summary>
        public MissionElement? CurrentElement { get; set; }

        /// <summary>
        /// All mission elements.
        /// </summary>
        public List<MissionElement> Elements { get; }

        /// <summary>
        /// Current mission goal.
        /// </summary>
        public MissionGoal? CurrentGoal { get; set; }

        /// <summary>
        /// All mission goals.
        /// </summary>
        public List<MissionGoal> Goals { get; }

        // --------------------------------------------------------------------
        // System Objects
        // --------------------------------------------------------------------

        

        /// <summary>
        /// Creates and adds a new mission element and sets it as CurrentElement.
        /// </summary>
        public MissionElement Add_Element()
        {
            var element = new MissionElement();
            CurrentElement = element;
            Elements.Add(element);
            OnMissionChanged();
            return element;
        }

        /// <summary>
        /// Creates and adds a new mission goal and sets it as CurrentGoal.
        /// </summary>
        public MissionGoal Add_Goal()
        {
            var goal = new MissionGoal();
            CurrentGoal = goal;
            Goals.Add(goal);   // fixed: previously added CurrentElement by mistake
            OnMissionChanged();
            return goal;
        }

        // --------------------------------------------------------------------
        // Events
        // --------------------------------------------------------------------

        /// <summary>
        /// Raised when mission content is added or removed (systems, elements, goals, etc.).
        /// </summary>
        public event EventHandler? MissionAddedOrRemoved;

        protected virtual void OnMissionChanged() =>
            MissionAddedOrRemoved?.Invoke(this, EventArgs.Empty);
    }
}
