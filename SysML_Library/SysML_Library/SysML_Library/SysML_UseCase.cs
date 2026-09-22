// SysML_UseCase.cs
// SysML UseCase element — a named use case in a use case diagram.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    /// <summary>A single step in a SysML use case scenario.</summary>
    public class SysML_UseCaseStep
    {
        public SysML_UseCaseStep(int stepNumber, string description)
        {
            StepNumber = stepNumber;
            Description = description ?? throw new ArgumentNullException(nameof(description));
        }

        public int StepNumber { get; set; }
        public string Description { get; set; }
    }

    /// <summary>
    /// A SysML use case: a named behaviour that the system must perform
    /// when an actor interacts with it.
    /// Used as a typed element in Umodel_UseCase_Diagram.
    /// </summary>
    public class SysML_UseCase : SysML_NamedElement
    {
        // MATLAB-compatible explicit overloads.

        /// <summary>Create a use case with name only.</summary>
        public SysML_UseCase(string name)
            : base(name, null) { }

        /// <summary>Create a use case with name and description — MATLAB-callable overload.</summary>
        public SysML_UseCase(string name, string description)
            : base(name, string.IsNullOrEmpty(description) ? null : description) { }

        public List<SysML_UseCaseStep> Steps { get; } = new();

        /// <summary>Requirements that have been derived from or that satisfy this use case.</summary>
        public List<SysML_Requirement> AssociatedRequirements { get; } = new();

        public SysML_UseCaseStep AddStep(string description)
        {
            var step = new SysML_UseCaseStep(Steps.Count + 1, description);
            Steps.Add(step);
            Touch();
            return step;
        }

        public void AssociateRequirement(SysML_Requirement req)
        {
            ArgumentNullException.ThrowIfNull(req);
            if (!AssociatedRequirements.Contains(req))
            {
                AssociatedRequirements.Add(req);
                Touch();
            }
        }

        public override string ToString() => $"«useCase» {Name}";
    }
}
