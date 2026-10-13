#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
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
    /// Represents a physical or engineering unit of measure.
    /// Refactored from DWM_UnitOfMeasure for clarity and modern C# conventions.
    /// </summary>
    public class UnitOfMeasure
    {
        // -----------------------------
        // Enumerations
        // -----------------------------
        public enum SystemOfUnitsEnum
        {
            SI = 0,
            CGS,
            US,
            GU,
            EMU,
            Other
        }

        // -----------------------------
        // Constructor
        // -----------------------------
        public UnitOfMeasure() { }

        // -----------------------------
        // Identification
        // -----------------------------
        /// <summary>The unit’s formal name (e.g., "meter").</summary>
        public string? Name { get; set; }

        /// <summary>Optional descriptive text for the unit.</summary>
        public string? Description { get; set; }

        /// <summary>Symbol for the unit (e.g., "m", "kg", "s").</summary>
        public string? SymbolName { get; set; }

        // -----------------------------
        // Data
        // -----------------------------
        /// <summary>Conversion factor relative to the system base unit.</summary>
        public double UnitValue { get; set; }

        /// <summary>System of units this unit belongs to (SI, CGS, etc.).</summary>
        public SystemOfUnitsEnum SystemOfUnits { get; set; }

        /// <summary>True if this unit is the base unit of its system (e.g., meter in SI).</summary>
        public bool IsBaseUnit { get; set; }

        // -----------------------------
        // Overrides
        // -----------------------------
        public override string ToString()
        {
            string baseFlag = IsBaseUnit ? " (base)" : string.Empty;
            return $"{Name ?? "Unnamed"} [{SymbolName ?? "?"}], {SystemOfUnits}{baseFlag}, Value={UnitValue}";
        }
    }
}
