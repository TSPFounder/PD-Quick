using System;
using System.Collections.Generic;
using System.Linq;

namespace SysML
{
    public sealed class SysML_Line
    {
        // MATLAB-compatible explicit overloads — MATLAB cannot resolve constructors
        // with optional parameters or nullable reference types.

        /// <summary>Create a line with type only (no endpoints or label).</summary>
        public SysML_Line(SysML_LineTypeEnum lineType)
        {
            Id = Guid.NewGuid();
            LineType = lineType;
        }

        /// <summary>Create a line with type and endpoints (no label) — MATLAB-callable overload.</summary>
        public SysML_Line(SysML_LineTypeEnum lineType, SysML_Block source, SysML_Block target)
        {
            Id = Guid.NewGuid();
            LineType = lineType;
            Rewire(source, target);
        }

        /// <summary>Create a line with type, endpoints, and label — MATLAB-callable overload.</summary>
        public SysML_Line(SysML_LineTypeEnum lineType, SysML_Block source, SysML_Block target, string label)
        {
            Id = Guid.NewGuid();
            LineType = lineType;
            Rewire(source, target);
            Rename(label);
        }

        public Guid Id { get; }

        public SysML_LineTypeEnum LineType { get; private set; }

        public SysML_Block? Source { get; private set; }

        public SysML_Block? Target { get; private set; }

        public string? Label { get; private set; }

        public IDictionary<string, object?> Metadata { get; } = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        public void Rewire(SysML_Block? source, SysML_Block? target)
        {
            Source = source;
            Target = target;
        }

        public void Rename(string? label)
        {
            Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        }

        public void SetMetadata(string key, object? value)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Metadata key is required", nameof(key));
            }

            Metadata[key.Trim()] = value;
        }

        public bool TryGetMetadata<T>(string key, out T? value)
        {
            if (!Metadata.TryGetValue(key, out var raw) || raw is not T typed)
            {
                value = default;
                return false;
            }

            value = typed;
            return true;
        }

        public static SysML_Line CreateAggregation(SysML_Diagram diagram, SysML_Block owningBlock, IEnumerable<SysML_Block> ownedBlocks)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(owningBlock);

            foreach (var block in ownedBlocks ?? Enumerable.Empty<SysML_Block>())
            {
                owningBlock.AddOwnedBlock(block);
            }

            // Use 1-arg constructor then Rewire so null target is allowed via the method (not constructor).
            var aggLine = new SysML_Line(SysML_LineTypeEnum.Aggregation);
            aggLine.Rewire(owningBlock, null);
            aggLine.Rename("Aggregation");
            return diagram.AddLine(aggLine);
        }

        public static SysML_Line CreateAssociation(SysML_Diagram diagram, SysML_Block firstBlock, SysML_Block secondBlock, string? label = null)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(firstBlock);
            ArgumentNullException.ThrowIfNull(secondBlock);

            return diagram.AddLine(new SysML_Line(SysML_LineTypeEnum.Association, firstBlock, secondBlock, label ?? string.Empty));
        }

        public static SysML_Line CreateComposition(SysML_Diagram diagram, SysML_Block compositeBlock, SysML_Block partBlock)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(compositeBlock);
            ArgumentNullException.ThrowIfNull(partBlock);

            compositeBlock.AddOwnedBlock(partBlock);
            return diagram.AddLine(new SysML_Line(SysML_LineTypeEnum.Composition, compositeBlock, partBlock, "Composition"));
        }

        public static SysML_Line CreateContainment(SysML_Diagram diagram, SysML_Block containingBlock, SysML_Block containedBlock)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(containingBlock);
            ArgumentNullException.ThrowIfNull(containedBlock);

            containingBlock.AddOwnedBlock(containedBlock);
            return diagram.AddLine(new SysML_Line(SysML_LineTypeEnum.Containment, containingBlock, containedBlock, "Containment"));
        }

        public static SysML_Line CreateGeneralization(SysML_Diagram diagram, SysML_Block derivedBlock, SysML_Block baseBlock)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(derivedBlock);
            ArgumentNullException.ThrowIfNull(baseBlock);

            return diagram.AddLine(new SysML_Line(SysML_LineTypeEnum.Generalization, derivedBlock, baseBlock, "Generalization"));
        }

        public enum SysML_LineTypeEnum
        {
            Aggregation = 0,
            Association,
            Composition,
            Containment,
            Dependency,
            Generalization,
            Lifeline,
            Message,
            Path,
            Realization,
            Usage
        }
    }
}
