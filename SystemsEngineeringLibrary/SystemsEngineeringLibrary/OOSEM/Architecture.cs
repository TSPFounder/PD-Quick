// Architecture.cs
// OOSEM Architecture Layer — Black-Box, Logical, and Physical architecture classes.
//
// Build sequence (per oosem-hierarchy.md):
//   1. SystemBlackBox (black-box view — what the system does)
//   2. LogicalArchitecture / LogicalComponent (white-box — how it's decomposed logically)
//   3. PhysicalArchitecture / PhysicalComponent (physical mapping — how it's built)

#nullable enable

using System;
using System.Collections.Generic;

namespace SE_Library
{
    // ─── Flow types shared across architecture layers ─────────────────────────

    public enum FlowType      { Material, Energy, Signal, Data }
    public enum PortDirection { In, Out, InOut }

    // ═══════════════════════════════════════════════════════════════════════════
    //  BLACK-BOX LAYER
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>An input or output port on the system boundary.</summary>
    public class SystemPort
    {
        public SystemPort(string name, PortDirection direction, FlowType flowType)
        {
            PortId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Direction = direction;
            FlowType = flowType;
        }

        public string PortId { get; }
        public string Name { get; set; }
        public PortDirection Direction { get; set; }
        public FlowType FlowType { get; set; }

        /// <summary>Reference to the InterfaceRequirement that drives this port.</summary>
        public string? InterfaceRequirementId { get; set; }
    }

    /// <summary>
    /// Black-box view of the item — describes what it does without revealing
    /// internal structure. Inputs, outputs, and allocated requirements only.
    /// </summary>
    public class SystemBlackBox
    {
        public SystemBlackBox(string name, string? description = null)
        {
            BlackBoxId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Description = description;
        }

        public string BlackBoxId { get; }
        public string Name { get; set; }
        public string? Description { get; set; }

        /// <summary>UModel activity or sequence diagram reference for behaviour.</summary>
        public string? BehaviorModelRef { get; set; }

        public List<SystemPort> Ports { get; } = new();
        public List<SystemRequirement> AllocatedRequirements { get; } = new();

        public SystemPort AddPort(string name, PortDirection direction, FlowType flowType)
        {
            var port = new SystemPort(name, direction, flowType);
            Ports.Add(port);
            return port;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  LOGICAL LAYER
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>A port on a logical component.</summary>
    public class LogicalPort
    {
        public LogicalPort(string name, PortDirection direction, FlowType flowType)
        {
            PortId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Direction = direction;
            FlowType = flowType;
        }

        public string PortId { get; }
        public string Name { get; set; }
        public PortDirection Direction { get; set; }
        public FlowType FlowType { get; set; }

        /// <summary>The logical port this one is connected to (wired interface).</summary>
        public LogicalPort? ConnectedTo { get; set; }
    }

    /// <summary>
    /// A connection (interface) between two logical components through a pair of ports.
    /// Corresponds to a connector line in the IBD diagram.
    /// </summary>
    public class LogicalInterface
    {
        public LogicalInterface(string name, LogicalComponent provided, LogicalComponent required,
            FlowType itemFlowType)
        {
            InterfaceId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            ProvidedComponent = provided ?? throw new ArgumentNullException(nameof(provided));
            RequiredComponent = required ?? throw new ArgumentNullException(nameof(required));
            ItemFlowType = itemFlowType;
        }

        public string InterfaceId { get; }
        public string Name { get; set; }
        public LogicalComponent ProvidedComponent { get; }
        public LogicalComponent RequiredComponent { get; }
        public FlowType ItemFlowType { get; set; }
    }

    /// <summary>
    /// A logical component: a named functional element in the white-box decomposition.
    /// Requirements are allocated to logical components; sub-components allow recursive decomposition.
    /// </summary>
    public class LogicalComponent
    {
        public LogicalComponent(string name, string? description = null)
        {
            ComponentId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Description = description;
        }

        public string ComponentId { get; }
        public string Name { get; set; }
        public string? Description { get; set; }

        /// <summary>UModel BDD diagram reference.</summary>
        public string? BDD_DiagramRef { get; set; }

        /// <summary>UModel IBD diagram reference.</summary>
        public string? IBD_DiagramRef { get; set; }

        public List<LogicalPort> Ports { get; } = new();
        public List<SystemRequirement> AllocatedRequirements { get; } = new();
        public List<LogicalComponent> SubComponents { get; } = new();
        public List<LogicalInterface> Interfaces { get; } = new();

        public LogicalPort AddPort(string name, PortDirection direction, FlowType flowType)
        {
            var port = new LogicalPort(name, direction, flowType);
            Ports.Add(port);
            return port;
        }
    }

    /// <summary>
    /// The full logical architecture for a single DWM item:
    /// the decomposition of the black-box system into logical components.
    /// </summary>
    public class LogicalArchitecture
    {
        public LogicalArchitecture(string itemId)
        {
            ArchitectureId = Guid.NewGuid().ToString();
            ItemId = itemId ?? throw new ArgumentNullException(nameof(itemId));
        }

        public string ArchitectureId { get; }
        public string ItemId { get; }
        public List<LogicalComponent> Components { get; } = new();

        public LogicalComponent AddComponent(string name, string? description = null)
        {
            var c = new LogicalComponent(name, description);
            Components.Add(c);
            return c;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  PHYSICAL LAYER
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>A port on a physical component.</summary>
    public class PhysicalPort
    {
        public PhysicalPort(string name, PortDirection direction, FlowType flowType)
        {
            PortId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Direction = direction;
            FlowType = flowType;
        }

        public string PortId { get; }
        public string Name { get; set; }
        public PortDirection Direction { get; set; }
        public FlowType FlowType { get; set; }
    }

    /// <summary>
    /// A physical connection between two physical components.
    /// </summary>
    public class PhysicalInterface
    {
        public PhysicalInterface(PhysicalComponent provided, PhysicalComponent required, string? connectorType = null)
        {
            ProvidedComponent = provided ?? throw new ArgumentNullException(nameof(provided));
            RequiredComponent = required ?? throw new ArgumentNullException(nameof(required));
            ConnectorType = connectorType;
        }

        public PhysicalComponent ProvidedComponent { get; }
        public PhysicalComponent RequiredComponent { get; }
        public string? ConnectorType { get; set; }
    }

    /// <summary>
    /// A physical component: maps to a real manufactured or procured part.
    /// Traces back to a logical component and forward to a CAD model.
    /// </summary>
    public class PhysicalComponent
    {
        public PhysicalComponent(string name, LogicalComponent? logicalRef = null, string? description = null)
        {
            ComponentId = Guid.NewGuid().ToString();
            Name = name ?? throw new ArgumentNullException(nameof(name));
            LogicalComponentRef = logicalRef;
            Description = description;
        }

        public string ComponentId { get; }
        public string Name { get; set; }
        public string? Description { get; set; }

        /// <summary>Trace to the logical component this physical component realises.</summary>
        public LogicalComponent? LogicalComponentRef { get; set; }

        // Material / procurement info
        public string? Material { get; set; }
        public string? Manufacturer { get; set; }
        public string? PartNumber { get; set; }

        /// <summary>Reference to the CAD model GUID in the database.</summary>
        public string? CADModelId { get; set; }

        /// <summary>Equipment used to manufacture or assemble this component.</summary>
        public List<CAD.ManufacturingTool> ManufacturingTools { get; set; } = new();

        public List<PhysicalPort> Ports { get; } = new();
        public List<SystemRequirement> AllocatedRequirements { get; } = new();
    }

    /// <summary>
    /// The full physical architecture for a single DWM item:
    /// the physical realisation of the logical architecture.
    /// </summary>
    public class PhysicalArchitecture
    {
        public PhysicalArchitecture(string itemId)
        {
            ArchitectureId = Guid.NewGuid().ToString();
            ItemId = itemId ?? throw new ArgumentNullException(nameof(itemId));
        }

        public string ArchitectureId { get; }
        public string ItemId { get; }
        public List<PhysicalComponent> Components { get; } = new();

        public PhysicalComponent AddComponent(string name, LogicalComponent? logicalRef = null, string? description = null)
        {
            var c = new PhysicalComponent(name, logicalRef, description);
            Components.Add(c);
            return c;
        }
    }
}
