// Umodel_IBD_Diagram.cs
// UModel COM implementation for SysML Internal Block Diagrams.
// All SysML typed parameters replaced with string arrays.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    public class Umodel_IBD_Diagram(UModelDocument myDoc) : UModelDiagram(myDoc)
    {
        public dynamic? MySysML_IBD_Interface { get; private set; }

        private const string DiagramTypeName = "SysML Internal Block Diagram";

        private const int PartX0     = 40;
        private const int PartY0     = 60;
        private const int PartWidth  = 160;
        private const int PartHeight = 100;
        private const int PartXStep  = 220;

        public void CreateIBD(string title)
            => CreateIBD(title, title,
                Array.Empty<string>(), Array.Empty<string>(),
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

        /// <summary>
        /// Create an Internal Block Diagram from parallel string arrays.
        /// partNames/partBlockTypes — one per part (parallel).
        /// connSrcParts/connTgtParts/connFlows — one per connector (parallel).
        /// </summary>
        public dynamic? CreateIBD(
            string   title,
            string   contextBlockName,
            string[] partNames,
            string[] partBlockTypes,
            string[] connSrcParts,
            string[] connTgtParts,
            string[] connFlows)
        {
            dynamic document = MyDoc?.MyUModelDocumentObj
                ?? throw new InvalidOperationException("No active UModel document.");

            title = string.IsNullOrWhiteSpace(title) ? "Internal Block Diagram" : title.Trim();

            dynamic guiDiagram = document.GuiRoot.InsertOwnedDiagramAt(
                0, document.RootPackage, DiagramTypeName);

            MySysML_IBD_Interface = guiDiagram;
            dynamic wnd = document.OpenDiagram(guiDiagram);

            try { guiDiagram.UMLElement.Name = contextBlockName; } catch { }

            // Parts in a row
            var partNodes = new Dictionary<string, dynamic>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < partNames.Length; i++)
            {
                string name      = partNames[i]     ?? string.Empty;
                string blockType = (partBlockTypes.Length > i
                                       ? partBlockTypes[i]
                                       : null) ?? "Block";
                int x = PartX0 + i * PartXStep;

                dynamic node = guiDiagram.AddUMLElement("Part", x, PartY0);
                node.SetRect(x, PartY0, x + PartWidth, PartY0 + PartHeight);
                try { node.UMLElement.Name = $"{name} : {blockType}"; } catch { }

                partNodes[name] = node;
            }

            // Connectors
            int connCount = Math.Min(connSrcParts.Length, connTgtParts.Length);

            for (int i = 0; i < connCount; i++)
            {
                string src  = connSrcParts[i] ?? string.Empty;
                string tgt  = connTgtParts[i] ?? string.Empty;
                string flow = (connFlows.Length > i ? connFlows[i] : null) ?? string.Empty;

                if (!partNodes.TryGetValue(src, out var srcNode)) continue;
                if (!partNodes.TryGetValue(tgt, out var tgtNode)) continue;

                dynamic connLine = wnd.Diagram.AddUMLLineElement("Connector", srcNode, tgtNode);
                if (!string.IsNullOrWhiteSpace(flow))
                    try { connLine.UMLElement.Name = flow; } catch { }
            }

            MyDoc.MyUModelDiagrams.Add(this);
            return guiDiagram;
        }
    }
}
