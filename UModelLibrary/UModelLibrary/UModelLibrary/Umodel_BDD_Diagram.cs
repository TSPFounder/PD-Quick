// Umodel_BDD_Diagram.cs
// UModel COM implementation for SysML Block Definition Diagrams.
// All SysML typed parameters replaced with string arrays.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    public class Umodel_BDD_Diagram(UModelDocument myDoc) : UModelDiagram(myDoc)
    {
        public dynamic? MySysML_BDD_Interface { get; private set; }

        private static readonly string[] DiagramTypeCandidates =
        [
            "SysML Block Definition Diagram",
            "SysML BDD",
            "UML Class Diagram",   // fallback — BDD is class-diagram-based in UML
        ];

        private const int BlockX0      = 20;
        private const int BlockY0      = 20;
        private const int BlockWidth   = 160;
        private const int BlockHeight  = 80;
        private const int BlockXStep   = 200;
        private const int BlockYStep   = 120;
        private const int BlocksPerRow = 4;

        public void CreateBDD(string title)
            => CreateBDD(title,
                Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
                Array.Empty<string>(), Array.Empty<string>(), string.Empty);

        /// <summary>
        /// Create a Block Definition Diagram from parallel string arrays.
        /// blockNames — one per block.
        /// lineSources/lineTargets/lineTypes/lineLabels — one per line (parallel).
        /// packageName — owner package name (empty = root package).
        /// </summary>
        public dynamic? CreateBDD(
            string   title,
            string[] blockNames,
            string[] lineSources,
            string[] lineTargets,
            string[] lineTypes,
            string[] lineLabels,
            string   packageName)
        {
            dynamic document = MyDoc?.MyUModelDocumentObj
                ?? throw new InvalidOperationException("No active UModel document.");

            title = string.IsNullOrWhiteSpace(title) ? "Block Definition Diagram" : title.Trim();

            dynamic ownerPackage = ResolvePackage(document, packageName);

            // ── Step 1: insert diagram ────────────────────────────────────────
            dynamic? guiDiagram = null;
            var step1Errors = new System.Collections.Generic.List<string>();

            foreach (string typeName in DiagramTypeCandidates)
            {
                try
                {
                    guiDiagram = document.GuiRoot.InsertOwnedDiagramAt(
                        0, ownerPackage, typeName);
                    Console.WriteLine($"[BDD-Step1] Created diagram with type: '{typeName}'");
                    break;
                }
                catch (Exception ex) { step1Errors.Add($"'{typeName}' → {ex.Message}"); }
            }

            if (guiDiagram is null)
                throw new InvalidOperationException(
                    "[BDD-Step1] InsertOwnedDiagramAt failed for all candidates.\n  " +
                    string.Join("\n  ", step1Errors));

            MySysML_BDD_Interface = guiDiagram;

            // ── Step 2: open diagram window ───────────────────────────────────
            dynamic? wnd = null;
            try { wnd = document.OpenDiagram(guiDiagram); }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"[BDD-Step2] OpenDiagram failed: {ex.Message}", ex);
            }

            // ── Step 3: add blocks ────────────────────────────────────────────
            var blockNodes = new Dictionary<string, dynamic>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < blockNames.Length; i++)
            {
                string name = blockNames[i] ?? string.Empty;
                int col = i % BlocksPerRow;
                int row = i / BlocksPerRow;
                int x   = BlockX0 + col * BlockXStep;
                int y   = BlockY0 + row * BlockYStep;

                dynamic node;
                try
                {
                    node = guiDiagram.AddUMLElement("Block", x, y);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"[BDD-Step3] AddUMLElement(\"Block\", {x}, {y}) failed for " +
                        $"block[{i}] '{name}'. Inner: {ex.Message}", ex);
                }

                try { node.SetRect(x, y, x + BlockWidth, y + BlockHeight); } catch { }
                SetElementName(node, name);
                blockNodes[name] = node;
            }

            // ── Step 4: add lines ─────────────────────────────────────────────
            int lineCount = Math.Min(lineSources.Length, lineTargets.Length);

            for (int i = 0; i < lineCount; i++)
            {
                string src = lineSources[i] ?? string.Empty;
                string tgt = lineTargets[i] ?? string.Empty;
                string lt  = (lineTypes.Length > i ? lineTypes[i] : null) ?? "Association";

                if (!blockNodes.TryGetValue(src, out var srcNode)) continue;
                if (!blockNodes.TryGetValue(tgt, out var tgtNode)) continue;

                try { wnd!.Diagram.AddUMLLineElement(lt, srcNode, tgtNode); }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        $"[BDD-Step4] AddUMLLineElement('{lt}') failed (non-fatal): {ex.Message}");
                }
            }

            MyDoc.MyUModelDiagrams.Add(this);
            return guiDiagram;
        }

        private static dynamic ResolvePackage(dynamic document, string? packageName)
        {
            if (string.IsNullOrWhiteSpace(packageName))
                return document.RootPackage;
            try
            {
                dynamic root  = document.RootPackage;
                int     count = root.OwnedMembersCount;
                for (int i = 0; i < count; i++)
                {
                    dynamic member = root.OwnedMemberAt(i);
                    if ((string)member.Name == packageName)
                        return member;
                }
                root.InsertPackagedElementAt(count, "Package");
                dynamic newPkg = root.OwnedMemberAt(count);
                newPkg.Name = packageName;
                return newPkg;
            }
            catch { return document.RootPackage; }
        }

        private static void SetElementName(dynamic node, string name)
        {
            try { node.UMLElement.Name = name; } catch { }
        }
    }
}
