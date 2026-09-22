// Umodel_UseCase_Diagram.cs
// UModel COM implementation for SysML Use Case Diagrams.
// All SysML typed parameters replaced with string arrays to avoid
// cross-assembly type identity failures when called from MATLAB.

#nullable enable

using System;
using System.Collections.Generic;

namespace SysML
{
    public class Umodel_UseCase_Diagram(UModelDocument myDoc) : UModelDiagram(myDoc)
    {
        public dynamic? MySysML_UseCase_Interface { get; private set; }

        // UModel accepts different type-name strings depending on whether the project
        // was created from a plain UML template or with the SysML profile loaded.
        // Try candidates in order; the first one that succeeds wins.
        private static readonly string[] DiagramTypeCandidates =
        [
            "SysML Use Case Diagram",   // SysML-profile project (most common for DWM)
            "UML Use Case Diagram",     // plain UML project
            "Use Case Diagram",         // some older/non-prefixed UModel versions
        ];

        private const int ActorX0     = 20;
        private const int ActorY0     = 20;
        private const int ActorWidth  = 80;
        private const int ActorHeight = 80;
        private const int ActorXStep  = 160;

        private const int UseCaseX0     = 20;
        private const int UseCaseY0     = 160;
        private const int UseCaseWidth  = 160;
        private const int UseCaseHeight = 60;
        private const int UseCaseXStep  = 200;

        public void CreateUseCaseDiagram(string title)
            => CreateUseCaseDiagram(title, Array.Empty<string>(), Array.Empty<string>());

        /// <summary>
        /// Create a Use Case diagram. actorNames and useCaseNames are plain string arrays
        /// — no SysML_Library dependency required.
        /// </summary>
        public dynamic? CreateUseCaseDiagram(
            string   title,
            string[] actorNames,
            string[] useCaseNames)
        {
            dynamic document = MyDoc?.MyUModelDocumentObj
                ?? throw new InvalidOperationException("No active UModel document.");

            title = string.IsNullOrWhiteSpace(title) ? "Use Case Diagram" : title.Trim();

            // ── Step 1: insert diagram ────────────────────────────────────────
            // Try each candidate type name; UModel throws if the name is unrecognised.
            dynamic? guiDiagram = null;
            string? succeededTypeName = null;
            var step1Errors = new System.Collections.Generic.List<string>();

            foreach (string typeName in DiagramTypeCandidates)
            {
                try
                {
                    guiDiagram = document.GuiRoot.InsertOwnedDiagramAt(
                        0, document.RootPackage, typeName);
                    succeededTypeName = typeName;
                    Console.WriteLine($"[UC-Step1] Created diagram with type: '{typeName}'");
                    break;
                }
                catch (Exception ex)
                {
                    step1Errors.Add($"'{typeName}' → {ex.Message}");
                }
            }

            if (guiDiagram is null)
            {
                throw new InvalidOperationException(
                    "[UC-Step1] InsertOwnedDiagramAt failed for all candidate type names. " +
                    "Check that the SysML (or UML) profile is loaded in the UModel project. " +
                    "Tried:\n  " + string.Join("\n  ", step1Errors));
            }

            MySysML_UseCase_Interface = guiDiagram;

            // ── Step 2: open diagram window ───────────────────────────────────
            dynamic? wnd = null;
            try
            {
                wnd = document.OpenDiagram(guiDiagram);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"[UC-Step2] OpenDiagram failed: {ex.Message}", ex);
            }

            // ── Step 3: add actors ────────────────────────────────────────────
            for (int i = 0; i < actorNames.Length; i++)
            {
                string name = actorNames[i] ?? string.Empty;
                int x = ActorX0 + i * ActorXStep;
                dynamic node;
                try
                {
                    node = guiDiagram.AddUMLElement("Actor", x, ActorY0);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"[UC-Step3] AddUMLElement(\"Actor\", {x}, {ActorY0}) failed for " +
                        $"actor[{i}] '{name}'. " +
                        $"The element type name may be wrong or the diagram may not be open. " +
                        $"Inner: {ex.Message}", ex);
                }

                try { node.SetRect(x, ActorY0, x + ActorWidth, ActorY0 + ActorHeight); } catch { }
                SetElementName(node, name);
            }

            // ── Step 4: add use cases ─────────────────────────────────────────
            for (int i = 0; i < useCaseNames.Length; i++)
            {
                string name = useCaseNames[i] ?? string.Empty;
                int x = UseCaseX0 + i * UseCaseXStep;
                dynamic node;
                try
                {
                    node = guiDiagram.AddUMLElement("UseCase", x, UseCaseY0);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"[UC-Step4] AddUMLElement(\"UseCase\", {x}, {UseCaseY0}) failed for " +
                        $"use case[{i}] '{name}'. " +
                        $"The element type name may be wrong. " +
                        $"Inner: {ex.Message}", ex);
                }

                try { node.SetRect(x, UseCaseY0, x + UseCaseWidth, UseCaseY0 + UseCaseHeight); } catch { }
                SetElementName(node, name);
            }

            // ── Step 5: name the root package ─────────────────────────────────
            try { document.RootPackage.Name = title; } catch { }

            MyDoc.MyUModelDiagrams.Add(this);
            return guiDiagram;
        }

        private static void SetElementName(dynamic node, string name)
        {
            try { node.UMLElement.Name = name; } catch { }
        }
    }
}
