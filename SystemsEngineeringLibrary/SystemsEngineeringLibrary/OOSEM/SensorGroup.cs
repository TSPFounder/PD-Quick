#nullable enable

using System;
using System.Collections.Generic;
using CAD;
using Mathematics;

using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Logical grouping of sensors within a subsystem.
    /// </summary>
    public sealed class SensorGroup 
    {
        // -----------------------------
        // Constructors
        // -----------------------------

        public SensorGroup()
        {
            Sensors = new List<Sensor>();
        }

        public SensorGroup(string name) : this()
        {
            Name = name;
        }

        // -----------------------------
        // Identification / metadata
        // -----------------------------

        /// <summary>
        /// Optional human-readable name for this sensor group (if supported by SubSystem).
        /// </summary>
        public string? Name { get; set; }

        // -----------------------------
        // Owned & Owning Objects
        // -----------------------------

        /// <summary>
        /// The currently selected / active sensor (for UI or editing scenarios).
        /// </summary>
        public Sensor? CurrentSensor { get; set; }

        /// <summary>
        /// All sensors belonging to this group.
        /// </summary>
        public List<Sensor> Sensors { get; }

        // -----------------------------
        // Convenience helpers
        // -----------------------------

        /// <summary>
        /// Adds a sensor to the group and optionally sets it as the current sensor.
        /// </summary>
        /// <param name="sensor">Sensor instance to add.</param>
        /// <param name="setAsCurrent">
        /// If true, sets <see cref="CurrentSensor"/> to the added sensor.
        /// </param>
        public void AddSensor(Sensor sensor, bool setAsCurrent = false)
        {
            if (sensor == null) throw new ArgumentNullException(nameof(sensor));

            Sensors.Add(sensor);

            if (setAsCurrent || CurrentSensor is null)
            {
                CurrentSensor = sensor;
            }
        }

        /// <summary>
        /// Removes a sensor from the group. If it was the current sensor,
        /// the current sensor is cleared or set to another existing sensor.
        /// </summary>
        public bool RemoveSensor(Sensor sensor)
        {
            if (sensor == null) throw new ArgumentNullException(nameof(sensor));

            var removed = Sensors.Remove(sensor);
            if (removed && ReferenceEquals(CurrentSensor, sensor))
            {
                CurrentSensor = Sensors.Count > 0 ? Sensors[^1] : null;
            }

            return removed;
        }

        /// <summary>
        /// Clears all sensors from the group.
        /// </summary>
        public void ClearSensors()
        {
            Sensors.Clear();
            CurrentSensor = null;
        }

        public override string ToString() =>
            $"{nameof(SensorGroup)}(Name={Name ?? "<unnamed>"}, Count={Sensors.Count})";
    }
}
