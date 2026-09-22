// SysML_Actor.cs
// SysML Actor element — a named participant (human or system) in a use case diagram.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    /// <summary>
    /// A SysML actor: a role played by an entity (human, subsystem, or external system)
    /// that interacts with the item under design.
    /// Used as a typed element in Umodel_UseCase_Diagram.
    /// </summary>
    public class SysML_Actor : SysML_NamedElement
    {
        // MATLAB-compatible explicit overloads — MATLAB cannot resolve constructors
        // with optional parameters or C# nullable reference types.

        /// <summary>Create an actor with name only (internal actor, no description).</summary>
        public SysML_Actor(string name)
            : base(name, null)
        {
            IsExternal = false;
        }

        /// <summary>Create an actor with all fields specified — MATLAB-callable overload.
        /// isExternalInt: pass 1 for external system, 0 for internal actor.
        /// MATLAB logical does not reliably coerce to System.Boolean in constructor
        /// resolution, so we accept int instead.</summary>
        public SysML_Actor(string name, int isExternalInt, string description)
            : base(name, string.IsNullOrEmpty(description) ? null : description)
        {
            IsExternal = isExternalInt != 0;
        }

        /// <summary>True if this actor is outside the system boundary (external system).</summary>
        public bool IsExternal { get; private set; }

        public List<SysML_UseCase> AssociatedUseCases { get; } = new();

        public void SetExternal(bool value = true)
        {
            IsExternal = value;
            Touch();
        }

        public override string ToString() => $"«actor» {Name}";
    }
}
