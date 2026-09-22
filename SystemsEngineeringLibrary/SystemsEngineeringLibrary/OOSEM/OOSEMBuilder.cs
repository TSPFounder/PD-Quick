// OOSEMBuilder.cs
// OOSEM System Model Builder — orchestrates the black-box → logical → physical
// decomposition for a single DWM item.
//
// Usage:
//   var builder = new OOSEMBuilder("Bike", "Human-powered transport");
//   builder.AddUseCase(riderActor, "Rider commutes to work");
//   builder.DeriveRequirements();
//   builder.DecomposeToLogical(new[]{"Frame","Drivetrain","Wheels","Brakes","RiderInterface"});
//   var result = builder.Build();

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace SE_Library
{
    /// <summary>
    /// The complete OOSEM model for one DWM item, returned by OOSEMBuilder.Build().
    /// </summary>
    public class OOSEMModel
    {
        public OOSEMModel(string itemId, string itemName)
        {
            ItemId = itemId;
            ItemName = itemName;
        }

        public string ItemId { get; }
        public string ItemName { get; }

        public SystemBlackBox BlackBox { get; internal set; } = null!;
        public LogicalArchitecture Logical { get; internal set; } = null!;
        public PhysicalArchitecture Physical { get; internal set; } = null!;

        public List<Actor> Actors { get; } = new();
        public List<UseCase> UseCases { get; } = new();
        public List<DWM_SE_Requirement> Requirements { get; } = new();
    }

    /// <summary>
    /// Fluent builder for the OOSEM decomposition of a DWM item.
    ///
    /// Follows the OOSEM sequence:
    ///   1. Define actors and use cases (black-box view)
    ///   2. Derive requirements from use cases
    ///   3. Decompose to logical architecture
    ///   4. Map to physical architecture
    ///   5. Allocate requirements to components
    ///   6. Build final OOSEMModel
    /// </summary>
    public class OOSEMBuilder
    {
        private readonly string _itemId;
        private readonly string _itemName;
        private readonly string? _itemDescription;

        private readonly List<Actor> _actors = new();
        private readonly List<UseCase> _useCases = new();
        private readonly List<DWM_SE_Requirement> _requirements = new();
        private readonly List<LogicalComponent> _logicalComponents = new();
        private readonly List<PhysicalComponent> _physicalComponents = new();
        private int _reqCounter = 1;

        public OOSEMBuilder(string itemId, string itemName, string? itemDescription = null)
        {
            _itemId = itemId ?? throw new ArgumentNullException(nameof(itemId));
            _itemName = itemName ?? throw new ArgumentNullException(nameof(itemName));
            _itemDescription = itemDescription;
        }

        // ── Actors ────────────────────────────────────────────────────────────

        public HumanActor AddHumanActor(string name, string? description = null)
        {
            var actor = new HumanActor(name, description);
            _actors.Add(actor);
            return actor;
        }

        public SystemActor AddSystemActor(string name, string? description = null)
        {
            var actor = new SystemActor(name, description);
            _actors.Add(actor);
            return actor;
        }

        public ExternalSystemActor AddExternalSystemActor(string name, string? description = null)
        {
            var actor = new ExternalSystemActor(name, description);
            _actors.Add(actor);
            return actor;
        }

        // ── Use Cases ─────────────────────────────────────────────────────────

        public UseCase AddUseCase(Actor primaryActor, string name, string? description = null)
        {
            var uc = new UseCase(name, primaryActor, description);
            _useCases.Add(uc);
            primaryActor.UseCases.Add(uc);
            return uc;
        }

        // ── Requirements ──────────────────────────────────────────────────────

        /// <summary>
        /// Add a functional requirement, optionally linking it to a use case.
        /// RequirementNumber is auto-generated as SYS-NNN if not provided.
        /// </summary>
        public FunctionalRequirement AddFunctionalRequirement(string title, string text,
            UseCase? derivedFrom = null, string? number = null)
        {
            var req = new FunctionalRequirement(number ?? NextReqNumber(), title, text);
            if (derivedFrom != null)
            {
                req.DerivedFrom.Add(derivedFrom);
                derivedFrom.DerivedRequirements.Add(req);
            }
            _requirements.Add(req);
            return req;
        }

        public PerformanceRequirement AddPerformanceRequirement(string title, string text,
            double threshold, string unit, double? objective = null,
            UseCase? derivedFrom = null, string? number = null)
        {
            var req = new PerformanceRequirement(number ?? NextReqNumber(), title, text, threshold, unit, objective);
            if (derivedFrom != null)
            {
                req.DerivedFrom.Add(derivedFrom);
                derivedFrom.DerivedRequirements.Add(req);
            }
            _requirements.Add(req);
            return req;
        }

        // ── Logical decomposition ─────────────────────────────────────────────

        /// <summary>Add a named logical component to the architecture.</summary>
        public LogicalComponent AddLogicalComponent(string name, string? description = null)
        {
            var c = new LogicalComponent(name, description);
            _logicalComponents.Add(c);
            return c;
        }

        /// <summary>Add multiple logical components by name in one call.</summary>
        public List<LogicalComponent> AddLogicalComponents(params string[] names)
        {
            return names.Select(n => AddLogicalComponent(n)).ToList();
        }

        // ── Physical mapping ──────────────────────────────────────────────────

        /// <summary>Add a physical component that realises a logical component.</summary>
        public PhysicalComponent AddPhysicalComponent(string name, LogicalComponent? logicalRef = null,
            string? description = null)
        {
            var c = new PhysicalComponent(name, logicalRef, description);
            _physicalComponents.Add(c);
            return c;
        }

        // ── Build ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Assemble the final OOSEMModel from all registered actors, use cases,
        /// requirements, and architecture layers.
        /// </summary>
        public OOSEMModel Build()
        {
            var model = new OOSEMModel(_itemId, _itemName);

            // Black box
            var bbox = new SystemBlackBox(_itemName, _itemDescription);
            foreach (var req in _requirements)
                bbox.AllocatedRequirements.Add(req);
            model.BlackBox = bbox;

            // Logical architecture
            var logical = new LogicalArchitecture(_itemId);
            foreach (var lc in _logicalComponents)
                logical.Components.Add(lc);
            model.Logical = logical;

            // Physical architecture
            var physical = new PhysicalArchitecture(_itemId);
            foreach (var pc in _physicalComponents)
                physical.Components.Add(pc);
            model.Physical = physical;

            // Actors, use cases, requirements
            model.Actors.AddRange(_actors);
            model.UseCases.AddRange(_useCases);
            model.Requirements.AddRange(_requirements);

            return model;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private string NextReqNumber() => $"SYS-{_reqCounter++:D3}";
    }
}
