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
    /// Represents a configuration item (hardware, software, or database)
    /// within the mission/system architecture.
    /// </summary>
    public class ConfigurationItem : SE_System
    {
        // --------------------------------------------------------------------
        // Enums
        // --------------------------------------------------------------------

        /// <summary>
        /// Configuration item type (hardware / software / database).
        /// </summary>
        public enum CI_TypeEnum
        {
            Hardware = 0,
            Software,
            Database
        }

        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------

        public ConfigurationItem()
        {
            // Initialize model collections expected by the base system.
            MyCAD_Models = new List<CAD_Model>();
            Subassemblies = new List<CAD_Assembly>();
           
            // Tag this system as a configuration item.
            SystemType = SystemTypeEnum.ConfigurationItem;
        }

        // --------------------------------------------------------------------
        // Properties
        // --------------------------------------------------------------------

        /// <summary>
        /// Configuration item name.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Configuration item version identifier.
        /// </summary>
        public string? Version { get; set; }

        /// <summary>
        /// Configuration item type (hardware / software / database).
        /// </summary>
        public CI_TypeEnum CI_Type { get; set; }

        /// <summary>
        /// Collection of CAD Models.
        /// </summary>
        public List<CAD_Model> MyCAD_Models { get; set; }

        /// <summary>
        /// Collection of CAD Assemblies.
        /// </summary>
        public List<CAD_Assembly> Subassemblies { get; set; }

    }
}

