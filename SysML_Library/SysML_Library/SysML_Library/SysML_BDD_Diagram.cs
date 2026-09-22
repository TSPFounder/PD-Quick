// SysML_BDD_Diagram.cs
// Typed Block Definition Diagram — shows the block types and their relationships
// (associations, generalisations, compositions) for a system or subsystem.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    /// <summary>
    /// A SysML Block Definition Diagram (BDD).
    /// Shows the types of blocks in a system and how they relate —
    /// generalisation hierarchies, associations, and compositions.
    /// </summary>
    public class SysML_BDD_Diagram : SysML_Diagram
    {
        // MATLAB-compatible explicit overloads.

        /// <summary>Create a BDD with name only.</summary>
        public SysML_BDD_Diagram(string name)
        {
            Configure(name, DiagramTypeEnum.BlockDefinition);
        }

        /// <summary>Create a BDD with name and item ID — MATLAB-callable overload.</summary>
        public SysML_BDD_Diagram(string name, string itemId)
        {
            Configure(name, DiagramTypeEnum.BlockDefinition);
            ItemId = string.IsNullOrEmpty(itemId) ? null : itemId;
        }

        /// <summary>DWM item GUID that owns this diagram.</summary>
        public string? ItemId { get; set; }

        // Blocks are in base SysML_Diagram.Blocks
        // Lines (associations, generalisations) are in base SysML_Diagram.Lines

        /// <summary>ValueProperties attached to blocks — keyed by block name.</summary>
        public Dictionary<string, List<SysML_ValueProperty>> ValueProperties { get; } = new();

        // ── Typed add helpers ─────────────────────────────────────────────────

        /// <summary>Add a hardware block to the BDD.</summary>
        public SysML_HardwareBlock AddHardwareBlock(string name, string? description = null)
        {
            var block = new SysML_HardwareBlock(name, description ?? string.Empty);
            AddBlock(block);
            return block;
        }

        /// <summary>Add a value property to a named block.</summary>
        public SysML_ValueProperty AddValueProperty(string blockName, string propertyName,
            string type, string? unit = null, string? defaultValue = null)
        {
            if (!ValueProperties.TryGetValue(blockName, out var list))
            {
                list = new List<SysML_ValueProperty>();
                ValueProperties[blockName] = list;
            }

            var vp = new SysML_ValueProperty(propertyName, type, unit, defaultValue);
            list.Add(vp);
            return vp;
        }

        /// <summary>Add a generalisation line between two blocks (child → parent).</summary>
        public SysML_Line AddGeneralisation(SysML_Block child, SysML_Block parent)
            => ConnectBlocks(SysML_Line.SysML_LineTypeEnum.Generalization, child, parent);

        /// <summary>Add an association line between two blocks.</summary>
        public SysML_Line AddAssociation(SysML_Block source, SysML_Block target, string? label = null)
            => ConnectBlocks(SysML_Line.SysML_LineTypeEnum.Association, source, target, label);

        /// <summary>Add a composition line (whole → part).</summary>
        public SysML_Line AddComposition(SysML_Block whole, SysML_Block part, string? label = null)
            => ConnectBlocks(SysML_Line.SysML_LineTypeEnum.Composition, whole, part, label);
    }
}
