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
    /// Sensor system definition within a mission/system architecture.
    /// Inherits from <see cref="SE_System"/> to participate in the
    /// broader system-of-systems model.
    /// </summary>
    public sealed class Sensor : SE_System
    {
        // -----------------------------
        // Enumerations
        // -----------------------------

        /// <summary>
        /// Logical classification of the sensor in the system hierarchy.
        /// </summary>
        public enum SystemTypeEnum
        {
            SoS = 0,
            SoI,
            Subsystem,
            ConfigurationItem,
            Other
        }

        // -----------------------------
        // Constructors
        // -----------------------------

        public Sensor()
        {
        }

        public Sensor(string name) : this()
        {
            Name = name; //
        }

        // -----------------------------
        // Relationships
        // -----------------------------

        /// <summary>
        /// The sensor group that owns this sensor, if any.
        /// </summary>
        public SensorGroup? Group { get; set; }

        // -----------------------------
        // Convenience
        // -----------------------------

        /// <summary>
        /// Optional system classification for this sensor.
        /// (If you already have something similar in DWM_System, you can
        /// remove this or wire it through there.)
        /// </summary>
        public SystemTypeEnum SystemType { get; set; } = SystemTypeEnum.ConfigurationItem;
        public override string ToString() =>
            $"{nameof(Sensor)}(Name={Name}, Type={SystemType}, Group={Group?.Name ?? "<none>"})";
    }
}

