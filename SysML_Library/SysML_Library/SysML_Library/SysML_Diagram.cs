using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace SysML
{
    public class SysML_Diagram
    {
        public string? Header { get; private set; }

        public DiagramTypeEnum DiagramType { get; private set; }

        public string? ModelElementType { get; private set; }

        public string? ModelElementName { get; private set; }

        public string? DiagramName { get; private set; }

        public string? DiagramUsage { get; private set; }

        public IList<SysML_Block> Blocks { get; } = new List<SysML_Block>();

        public IList<SysML_Line> Lines { get; } = new List<SysML_Line>();

        public SysML_Diagram Configure(string? diagramName, DiagramTypeEnum type)
        {
            DiagramName = string.IsNullOrWhiteSpace(diagramName) ? null : diagramName.Trim();
            DiagramType = type;
            return this;
        }

        public SysML_Diagram DescribeUsage(string? usage)
        {
            DiagramUsage = string.IsNullOrWhiteSpace(usage) ? null : usage.Trim();
            return this;
        }

        public SysML_Diagram SetHeader(string? header)
        {
            Header = string.IsNullOrWhiteSpace(header) ? null : header.Trim();
            return this;
        }

        public SysML_Diagram SetModelElement(string? elementName, string? elementType)
        {
            ModelElementName = string.IsNullOrWhiteSpace(elementName) ? null : elementName.Trim();
            ModelElementType = string.IsNullOrWhiteSpace(elementType) ? null : elementType.Trim();
            return this;
        }

        public SysML_Block AddBlock(SysML_Block block)
        {
            ArgumentNullException.ThrowIfNull(block);

            if (!Blocks.Contains(block))
            {
                Blocks.Add(block);
            }

            return block;
        }

        public bool RemoveBlock(Guid blockId)
        {
            var block = Blocks.FirstOrDefault(b => b.Id == blockId);
            if (block is null)
            {
                return false;
            }

            Blocks.Remove(block);
            return true;
        }

        public SysML_Line AddLine(SysML_Line line)
        {
            ArgumentNullException.ThrowIfNull(line);
            Lines.Add(line);
            return line;
        }

        public SysML_Line ConnectBlocks(SysML_Line.SysML_LineTypeEnum lineType, SysML_Block source, SysML_Block target, string? label = null)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(target);

            return AddLine(new SysML_Line(lineType, source, target, label ?? string.Empty));
        }

        public IReadOnlyCollection<SysML_Block> FindBlocks(Func<SysML_Block, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return new ReadOnlyCollection<SysML_Block>(Blocks.Where(predicate).ToList());
        }

        public enum DiagramTypeEnum
        {
            Package = 0,
            BlockDefinition,
            InternalBlock,
            Activity,
            Sequence,
            StateMachine,
            UseCase,
            Requirements,
            Parametric
        }
    }
}
