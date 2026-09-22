// SysML_MatlabFactory.cs
// Static factory helpers designed for MATLAB .NET interop.
//
// Problem: MATLAB's constructor overload resolver cannot reliably coerce
// MATLAB types (logical, double, char) to C# types (bool, int, string)
// when choosing among constructor overloads.  Static methods with unique
// names bypass overload resolution entirely — MATLAB finds the method by
// name and coerces char arrays → System.String without ambiguity.
//
// All boolean-like parameters are passed as strings ("y"/"1"/"true" = true).
// All optional strings default to empty ("") from MATLAB callers.

namespace SysML
{
    /// <summary>
    /// MATLAB-callable static factory for SysML element objects.
    /// Use these instead of constructors when calling from MATLAB.
    /// </summary>
    public static class SysML_MatlabFactory
    {
        // ── Actor ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Create a SysML_Actor.
        /// isExternalStr: "y", "1", or "true" → external; anything else → internal.
        /// </summary>
        public static SysML_Actor CreateActor(string name, string isExternalStr, string description)
        {
            int ext = IsTrue(isExternalStr) ? 1 : 0;
            return new SysML_Actor(name, ext, description ?? string.Empty);
        }

        // ── UseCase ────────────────────────────────────────────────────────────

        /// <summary>Create a SysML_UseCase.</summary>
        public static SysML_UseCase CreateUseCase(string name, string description)
            => new SysML_UseCase(name, description ?? string.Empty);

        // ── Requirement ────────────────────────────────────────────────────────

        /// <summary>Create a SysML_Requirement (no description).</summary>
        public static SysML_Requirement CreateRequirement(
            string requirementId, string name, string text)
            => new SysML_Requirement(requirementId, name, text);

        /// <summary>Create a SysML_Requirement with description.</summary>
        public static SysML_Requirement CreateRequirementFull(
            string requirementId, string name, string text, string description)
            => new SysML_Requirement(requirementId, name, text, description ?? string.Empty);

        // ── Block ──────────────────────────────────────────────────────────────

        /// <summary>Create a SysML_HardwareBlock.</summary>
        public static SysML_HardwareBlock CreateBlock(string name, string description)
            => new SysML_HardwareBlock(name, description ?? string.Empty);

        // ── Line ───────────────────────────────────────────────────────────────

        /// <summary>Create a SysML_Line with two endpoints and a label.</summary>
        public static SysML_Line CreateLine(
            SysML_Line.SysML_LineTypeEnum lineType,
            SysML_Block source,
            SysML_Block target,
            string label)
            => new SysML_Line(lineType, source, target, label ?? string.Empty);

        /// <summary>Create a SysML_Line with two endpoints and no label.</summary>
        public static SysML_Line CreateLine3(
            SysML_Line.SysML_LineTypeEnum lineType,
            SysML_Block source,
            SysML_Block target)
            => new SysML_Line(lineType, source, target);

        // ── Diagrams ───────────────────────────────────────────────────────────

        /// <summary>Create a SysML_UseCaseDiagram.</summary>
        public static SysML_UseCaseDiagram CreateUseCaseDiagram(string name, string itemId)
            => new SysML_UseCaseDiagram(name, itemId ?? string.Empty);

        /// <summary>Create a SysML_RequirementsDiagram.</summary>
        public static SysML_RequirementsDiagram CreateRequirementsDiagram(string name, string itemId)
            => new SysML_RequirementsDiagram(name, itemId ?? string.Empty);

        /// <summary>Create a SysML_BDD_Diagram.</summary>
        public static SysML_BDD_Diagram CreateBDD(string name, string itemId)
            => new SysML_BDD_Diagram(name, itemId ?? string.Empty);

        // ── Typed array builders ───────────────────────────────────────────────
        // Use these instead of NET.createArray in MATLAB.  Both the array and
        // the objects it holds must come from the same assembly instance so
        // that .NET type identity is satisfied on assignment.

        /// <summary>Allocate a SysML_Actor array of the given length.</summary>
        public static SysML_Actor[] CreateActorArray(int count)
            => new SysML_Actor[count];

        /// <summary>Allocate a SysML_UseCase array of the given length.</summary>
        public static SysML_UseCase[] CreateUseCaseArray(int count)
            => new SysML_UseCase[count];

        // ── Relationship ───────────────────────────────────────────────────────

        /// <summary>Create a DeriveReqt relationship.</summary>
        public static SysML_RequirementRelationship CreateDeriveReqt(
            SysML_Requirement child, SysML_Requirement parent)
            => new SysML_RequirementRelationship(
                RequirementRelationshipType.DeriveReqt, child, parent);

        /// <summary>Create a Satisfy relationship.</summary>
        public static SysML_RequirementRelationship CreateSatisfy(
            SysML_Requirement req, SysML_Requirement supplier)
            => new SysML_RequirementRelationship(
                RequirementRelationshipType.Satisfy, req, supplier);

        // ── Private helpers ────────────────────────────────────────────────────

        private static bool IsTrue(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s == "1"
                || string.Equals(s, "y",    System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "yes",  System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "true", System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
