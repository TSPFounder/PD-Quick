// SystemRequirement.cs
// OOSEM Requirement layer — the SE_Requirement hierarchy.
// These classes represent "shall-level" requirements derived from use cases
// and traced forward through CAD, Simscape, and analysis.

#nullable enable

using System;
using System.Collections.Generic;

namespace SE_Library
{
    // ─── Enumerations ────────────────────────────────────────────────────────

    public enum RequirementPriority   { Shall, Should, May }
    public enum VerificationMethod    { Analysis, Test, Inspection, Demonstration }
    public enum VerificationResult    { Pass, Fail, Inconclusive, NotRun }

    public enum SE_RequirementType
    {
        Functional,
        Performance,
        Interface,
        Physical,
        Quality,
        Constraint
    }

    // ─── SystemRequirement (base) ────────────────────────────────────────────

    /// <summary>
    /// A single shall-level requirement in the OOSEM pipeline.
    /// Derived from a UseCase, allocated to logical and physical components,
    /// and verified by analysis results.
    /// </summary>
    public class SystemRequirement
    {
        public SystemRequirement(string requirementNumber, string title, string text,
            SE_RequirementType type = SE_RequirementType.Functional)
        {
            RequirementId = Guid.NewGuid().ToString();
            RequirementNumber = requirementNumber ?? throw new ArgumentNullException(nameof(requirementNumber));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Type = type;
            Priority = RequirementPriority.Shall;
            Verification = VerificationMethod.Analysis;
            CreatedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
        }

        // Identification
        public string RequirementId { get; }

        /// <summary>Formatted number, e.g. "SYS-001".</summary>
        public string RequirementNumber { get; set; }
        public string Title { get; set; }
        public string Text { get; set; }
        public SE_RequirementType Type { get; set; }

        // Classification
        public RequirementPriority Priority { get; set; }
        public VerificationMethod Verification { get; set; }

        /// <summary>UModel diagram reference (path + diagram name).</summary>
        public string? UModelDiagramRef { get; set; }

        // Timestamps
        public DateTime CreatedAt { get; }
        public DateTime UpdatedAt { get; private set; }

        // Traceability — derivation
        public List<UseCase> DerivedFrom { get; } = new();
        public List<SystemRequirement> DerivedRequirements { get; } = new();

        // Traceability — allocation
        public List<LogicalComponent> AllocatedToLogical { get; } = new();
        public List<PhysicalComponent> AllocatedToPhysical { get; } = new();

        // Verification
        public VerificationResult VerificationResultValue { get; private set; } = VerificationResult.NotRun;
        public string? VerificationNotes { get; private set; }

        public void RecordVerification(VerificationResult result, string? notes = null)
        {
            VerificationResultValue = result;
            VerificationNotes = notes;
            Touch();
        }

        protected void Touch() => UpdatedAt = DateTime.UtcNow;

        public override string ToString() => $"{RequirementNumber}: {Title}";
    }

    // ─── FunctionalRequirement ────────────────────────────────────────────────

    /// <summary>A requirement specifying what the item must do.</summary>
    public class FunctionalRequirement : SystemRequirement
    {
        public FunctionalRequirement(string number, string title, string text)
            : base(number, title, text, SE_RequirementType.Functional) { }
    }

    // ─── PerformanceRequirement ───────────────────────────────────────────────

    /// <summary>A requirement specifying how well the item must perform, with threshold and objective values.</summary>
    public class PerformanceRequirement : SystemRequirement
    {
        public PerformanceRequirement(string number, string title, string text,
            double threshold, string unit, double? objective = null)
            : base(number, title, text, SE_RequirementType.Performance)
        {
            Threshold = threshold;
            Unit = unit ?? throw new ArgumentNullException(nameof(unit));
            Objective = objective;
        }

        /// <summary>Minimum acceptable value (shall meet this).</summary>
        public double Threshold { get; set; }

        /// <summary>Ideal / goal value (nice-to-have).</summary>
        public double? Objective { get; set; }

        /// <summary>Unit of measure (e.g. "m/s", "kg", "N·m").</summary>
        public string Unit { get; set; }
    }

    // ─── InterfaceRequirement ─────────────────────────────────────────────────

    /// <summary>A requirement specifying how the item interfaces with other systems or actors.</summary>
    public class InterfaceRequirement : SystemRequirement
    {
        public InterfaceRequirement(string number, string title, string text)
            : base(number, title, text, SE_RequirementType.Interface) { }

        public string? InterfaceType { get; set; }      // e.g. "Mechanical", "Electrical", "Data"
        public string? ConnectsTo { get; set; }         // Name of the interfacing system
    }

    // ─── PhysicalRequirement ─────────────────────────────────────────────────

    /// <summary>A requirement specifying physical constraints (size, weight, material).</summary>
    public class PhysicalRequirement : SystemRequirement
    {
        public PhysicalRequirement(string number, string title, string text)
            : base(number, title, text, SE_RequirementType.Physical) { }
    }

    // ─── QualityRequirement ───────────────────────────────────────────────────

    /// <summary>A requirement specifying quality attributes (reliability, safety, maintainability).</summary>
    public class QualityRequirement : SystemRequirement
    {
        public QualityRequirement(string number, string title, string text)
            : base(number, title, text, SE_RequirementType.Quality) { }
    }

    // ─── ConstraintRequirement ────────────────────────────────────────────────

    /// <summary>A requirement specifying a design or regulatory constraint the item must comply with.</summary>
    public class ConstraintRequirement : SystemRequirement
    {
        public ConstraintRequirement(string number, string title, string text)
            : base(number, title, text, SE_RequirementType.Constraint) { }
    }
}
