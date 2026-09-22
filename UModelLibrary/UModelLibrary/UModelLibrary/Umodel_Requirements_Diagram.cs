// Umodel_Requirements_Diagram.cs
// UModel COM implementation for SysML Requirements Diagrams.
// All SysML typed parameters replaced with string arrays.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    public class Umodel_Requirements_Diagram(UModelDocument myDoc) : UModelDiagram(myDoc)
    {
        public dynamic? MySysML_Requirements_Interface { get; private set; }

        private static readonly string[] DiagramTypeCandidates =
        [
            "SysML Requirements Diagram",
            "SysML Requirement Diagram",
            "UML Requirements Diagram",
            "Requirements Diagram",
        ];

        private const int ReqX0      = 20;
        private const int ReqY0      = 20;
        private const int ReqWidth   = 200;
        private const int ReqHeight  = 80;
        private const int ReqXStep   = 240;
        private const int ReqYStep   = 120;
        private const int ReqsPerRow = 4;

        public void CreateRequirementsDiagram(string title)
            => CreateRequirementsDiagram(title,
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

        /// <summary>
        /// Create a Requirements diagram from parallel string arrays.
        /// reqIds/reqNames/reqTexts — one entry per requirement.
        /// relClientIds/relSupplierIds/relTypes — one entry per relationship.
        /// </summary>
        public dynamic? CreateRequirementsDiagram(
            string   title,
            string[] reqIds,
            string[] reqNames,
            string[] reqTexts,
            string[] relClientIds,
            string[] relSupplierIds,
            string[] relTypes)
        {
            dynamic document = MyDoc?.MyUModelDocumentObj
                ?? throw new InvalidOperationException("No active UModel document.");

            title = string.IsNullOrWhiteSpace(title) ? "Requirements Diagram" : title.Trim();

            // ── Step 1: insert diagram ────────────────────────────────────────
            dynamic? guiDiagram = null;
            var step1Errors = new System.Collections.Generic.List<string>();

            foreach (string typeName in DiagramTypeCandidates)
            {
                try
                {
                    guiDiagram = document.GuiRoot.InsertOwnedDiagramAt(
                        0, document.RootPackage, typeName);
                    Console.WriteLine($"[REQ-Step1] Created diagram with type: '{typeName}'");
                    break;
                }
                catch (Exception ex) { step1Errors.Add($"'{typeName}' → {ex.Message}"); }
            }

            if (guiDiagram is null)
                throw new InvalidOperationException(
                    "[REQ-Step1] InsertOwnedDiagramAt failed for all candidates.\n  " +
                    string.Join("\n  ", step1Errors));

            MySysML_Requirements_Interface = guiDiagram;

            // ── Step 2: open diagram window ───────────────────────────────────
            dynamic? wnd = null;
            try { wnd = document.OpenDiagram(guiDiagram); }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"[REQ-Step2] OpenDiagram failed: {ex.Message}", ex);
            }

            // ── Step 3: add requirement boxes ─────────────────────────────────
            int count = Math.Min(reqIds.Length, Math.Min(reqNames.Length, reqTexts.Length));
            var reqNodes = new Dictionary<string, dynamic>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < count; i++)
            {
                int col = i % ReqsPerRow;
                int row = i / ReqsPerRow;
                int x   = ReqX0 + col * ReqXStep;
                int y   = ReqY0 + row * ReqYStep;

                dynamic node;
                try
                {
                    node = guiDiagram.AddUMLElement("Requirement", x, y);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"[REQ-Step3] AddUMLElement(\"Requirement\", {x}, {y}) failed for " +
                        $"req[{i}] '{reqNames[i]}'. Element type name may be wrong. " +
                        $"Inner: {ex.Message}", ex);
                }

                try { node.SetRect(x, y, x + ReqWidth, y + ReqHeight); } catch { }
                SetRequirementFields(node,
                    reqIds[i]   ?? string.Empty,
                    reqNames[i] ?? string.Empty,
                    reqTexts[i] ?? string.Empty);

                reqNodes[reqIds[i] ?? string.Empty] = node;
            }

            // ── Step 4: add relationship lines ────────────────────────────────
            int relCount = Math.Min(relClientIds.Length,
                           Math.Min(relSupplierIds.Length, relTypes.Length));

            for (int i = 0; i < relCount; i++)
            {
                string clientId   = relClientIds[i]   ?? string.Empty;
                string supplierId = relSupplierIds[i] ?? string.Empty;
                string relType    = relTypes[i]        ?? "DeriveReqt";

                if (!reqNodes.TryGetValue(clientId,   out var clientNode))   continue;
                if (!reqNodes.TryGetValue(supplierId, out var supplierNode)) continue;

                try { wnd!.Diagram.AddUMLLineElement(relType, clientNode, supplierNode); }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        $"[REQ-Step4] AddUMLLineElement('{relType}') failed (non-fatal): {ex.Message}");
                }
            }

            MyDoc.MyUModelDiagrams.Add(this);
            return guiDiagram;
        }

        private static void SetRequirementFields(dynamic node, string reqId, string name, string text)
        {
            try { node.UMLElement.Name = name; } catch { }
            try
            {
                dynamic tv = node.UMLElement.TaggedValues.GetByName("Id");
                if (tv != null) tv.Value = reqId;
            }
            catch { }
            try
            {
                dynamic tv = node.UMLElement.TaggedValues.GetByName("Text");
                if (tv != null) tv.Value = text;
            }
            catch { }
        }
    }
}
