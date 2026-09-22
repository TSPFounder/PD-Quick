// SysML_ValueProperty.cs
// SysML ValueProperty — a typed, unit-bearing property on a SysML_Block.
// Used to represent quantitative properties (mass, velocity, gear ratio, etc.)
// in BDD and parametric diagrams.

#nullable enable

using System;

namespace SysML
{
    /// <summary>
    /// A SysML value property: a named, typed property on a block with an optional unit and default value.
    /// Corresponds to a valueProperty compartment entry in a BDD block.
    /// </summary>
    public class SysML_ValueProperty : SysML_NamedElement
    {
        public SysML_ValueProperty(string name, string type, string? unit = null,
            string? defaultValue = null, string? description = null)
            : base(name, description)
        {
            Type = type ?? throw new ArgumentNullException(nameof(type));
            Unit = unit;
            DefaultValue = defaultValue;
        }

        /// <summary>Value type (e.g. "Real", "Integer", "Boolean", "String").</summary>
        public string Type { get; set; }

        /// <summary>Unit of measure (e.g. "kg", "m/s", "N·m").</summary>
        public string? Unit { get; set; }

        /// <summary>Default value as a string (e.g. "0.0", "true").</summary>
        public string? DefaultValue { get; set; }

        public override string ToString() =>
            Unit != null
                ? $"{Name} : {Type} [{Unit}] = {DefaultValue ?? "—"}"
                : $"{Name} : {Type} = {DefaultValue ?? "—"}";
    }
}
