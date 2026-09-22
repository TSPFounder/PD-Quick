// SysML_IBD_Diagram.cs
// Typed Internal Block Diagram — shows the internal structure of one block:
// its parts, ports, and the connectors (item flows) between them.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    /// <summary>A part (property) in an IBD, representing a contained block instance.</summary>
    public class SysML_Part
    {
        public SysML_Part(string name, SysML_Block type, string? description = null)
        {
            PartId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            BlockType = type ?? throw new ArgumentNullException(nameof(type));
            Description = description;
        }

        public string PartId { get; }
        public string Name { get; set; }
        public SysML_Block BlockType { get; }
        public string? Description { get; set; }
        public List<SysML_Port> Ports { get; } = new();
    }

    /// <summary>A connector (item flow) between two ports in an IBD.</summary>
    public class SysML_Connector
    {
        public SysML_Connector(SysML_Port sourcePort, SysML_Port targetPort, string? itemFlowType = null)
        {
            SourcePort = sourcePort ?? throw new ArgumentNullException(nameof(sourcePort));
            TargetPort = targetPort ?? throw new ArgumentNullException(nameof(targetPort));
            ItemFlowType = itemFlowType;
        }

        public SysML_Port SourcePort { get; }
        public SysML_Port TargetPort { get; }

        /// <summary>What flows across this connector (e.g. "Torque", "ControlSignal").</summary>
        public string? ItemFlowType { get; set; }
    }

    /// <summary>
    /// A SysML Internal Block Diagram (IBD).
    /// Shows the internal structure of the context block — its parts (contained
    /// block instances), ports on those parts, and connectors between them.
    /// </summary>
    public class SysML_IBD_Diagram : SysML_Diagram
    {
        // MATLAB-compatible explicit overloads.

        /// <summary>Create an IBD with context block only (no item ID).</summary>
        public SysML_IBD_Diagram(string name, SysML_Block contextBlock)
        {
            Configure(name, DiagramTypeEnum.InternalBlock);
            ContextBlock = contextBlock ?? throw new ArgumentNullException(nameof(contextBlock));
        }

        /// <summary>Create an IBD with context block and item ID — MATLAB-callable overload.</summary>
        public SysML_IBD_Diagram(string name, SysML_Block contextBlock, string itemId)
        {
            Configure(name, DiagramTypeEnum.InternalBlock);
            ContextBlock = contextBlock ?? throw new ArgumentNullException(nameof(contextBlock));
            ItemId = string.IsNullOrEmpty(itemId) ? null : itemId;
        }

        /// <summary>DWM item GUID that owns this diagram.</summary>
        public string? ItemId { get; set; }

        /// <summary>The block whose internals this diagram describes.</summary>
        public SysML_Block ContextBlock { get; }

        public List<SysML_Part> Parts { get; } = new();
        public List<SysML_Connector> Connectors { get; } = new();

        // ── Typed add helpers ─────────────────────────────────────────────────

        public SysML_Part AddPart(string name, SysML_Block type, string? description = null)
        {
            var part = new SysML_Part(name, type, description);
            Parts.Add(part);
            return part;
        }

        public SysML_Connector Connect(SysML_Port sourcePort, SysML_Port targetPort,
            string? itemFlowType = null)
        {
            var connector = new SysML_Connector(sourcePort, targetPort, itemFlowType);
            Connectors.Add(connector);
            return connector;
        }
    }
}
