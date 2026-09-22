using System;
using System.Collections.Generic;
using System.Linq;
using CAD;


namespace SysML
{
    public class SysML_Model
    {
        public SysML_Model()
        {
        }

        public IList<SysML_Diagram> Diagrams { get; } = new List<SysML_Diagram>();

        public SysML_Diagram? CurrentDiagram { get; private set; }

        public SysML_Model AddDiagram(SysML_Diagram diagram)
        {
            ArgumentNullException.ThrowIfNull(diagram);

            if (!Diagrams.Contains(diagram))
            {
                Diagrams.Add(diagram);
            }

            CurrentDiagram ??= diagram;
            return this;
        }

        public SysML_Model CreateDiagram(string name, SysML_Diagram.DiagramTypeEnum type, string? usage = null)
        {
            var diagram = new SysML_Diagram()
                .Configure(name, type)
                .DescribeUsage(usage);

            return AddDiagram(diagram);
        }

        public bool TrySetCurrentDiagram(string diagramName)
        {
            if (string.IsNullOrWhiteSpace(diagramName))
            {
                return false;
            }

            var diagram = Diagrams.FirstOrDefault(d => string.Equals(d.DiagramName, diagramName, StringComparison.OrdinalIgnoreCase));
            if (diagram is null)
            {
                return false;
            }

            CurrentDiagram = diagram;
            return true;
        }

        public bool RemoveDiagram(string diagramName)
        {
            if (string.IsNullOrWhiteSpace(diagramName))
            {
                return false;
            }

            var diagram = Diagrams.FirstOrDefault(d => string.Equals(d.DiagramName, diagramName, StringComparison.OrdinalIgnoreCase));
            if (diagram is null)
            {
                return false;
            }

            var removed = Diagrams.Remove(diagram);
            if (removed && ReferenceEquals(CurrentDiagram, diagram))
            {
                CurrentDiagram = Diagrams.FirstOrDefault();
            }

            return removed;
        }
    }
}
