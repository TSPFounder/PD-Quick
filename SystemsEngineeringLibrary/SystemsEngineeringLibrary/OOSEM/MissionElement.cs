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
    /// Represents a mission element such as a stakeholder, user, adversary, system,
    /// scenario, scene, or configuration item.
    /// </summary>
    public class MissionElement
    {
        // ------------------------------------------------------------
        // Enums
        // ------------------------------------------------------------
        public enum ElementTypeEnum
        {
            Stakeholder = 0,
            User,
            FoS,
            SoS,
            SoI,
            Subsystem,
            ConfigurationItem,
            UseCase,
            MissionScenario,
            MissionScene,
            MissionStage,
            Other,
            // Append new values: persisted databases store these enum values as integers.
            Component
        }

        // ------------------------------------------------------------
        // Constructor
        // ------------------------------------------------------------
        public MissionElement()
        {
            
        }

        // ------------------------------------------------------------
        // Identification
        // ------------------------------------------------------------
        public string? MissionElementID { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }

        // ------------------------------------------------------------
        // Definition
        // ------------------------------------------------------------
        public ElementTypeEnum MyType { get; set; }

        // ------------------------------------------------------------
        // Relationships
        // ------------------------------------------------------------
        public Mission? MyMission { get; set; }

        

        // ------------------------------------------------------------
        // Debug & Logging
        // ------------------------------------------------------------
        public override string ToString() =>
            $"{nameof(MissionElement)}: {Name ?? "<unnamed>"} ({MyType})";
    }
}

