// UModelFactory.cs
// High-level factory for DWM Stage 1 diagram creation.
// All SysML typed parameters replaced with string arrays to avoid
// cross-assembly type identity failures from MATLAB.

#nullable enable

using System;
using System.IO;

namespace SysML
{
    /// <summary>Result bundle returned after diagram creation for one item.</summary>
    public class UModelDiagramResult
    {
        public string ItemId { get; set; } = string.Empty;
        public string? UseCaseDiagramTitle      { get; set; }
        public string? RequirementsDiagramTitle { get; set; }
        public string? BDD_DiagramTitle         { get; set; }
        public string? IBD_DiagramTitle         { get; set; }
        public string? ProjectFilePath          { get; set; }
    }

    /// <summary>Orchestrates UModel COM calls for the DWM Stage 1 diagram set.</summary>
    public class UModelFactory : IDisposable
    {
        private readonly UModelApp _app;
        private UModelDocument?    _doc;
        private bool               _disposed;

        public UModelFactory()
        {
            _app = new UModelApp();
            if (!_app.CreateUModelApp())
                throw new InvalidOperationException(
                    "Could not launch UModel. " + _app.LastError);
        }

        // ── Project management ─────────────────────────────────────────────────

        public void OpenOrCreateProject(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path must be provided.", nameof(filePath));

            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            if (_app.CurrentApplication == null)
                throw new InvalidOperationException("UModel application is not running.");

            if (File.Exists(filePath))
                _app.CurrentApplication.OpenDocument(filePath);
            else
            {
                var newDoc = _app.CurrentApplication.NewDocument();
                newDoc.SaveAs(filePath);
            }

            _doc = new UModelDocument(_app);
        }

        public void Save()
        {
            try { _doc?.MyUModelDocumentObj?.Save(); } catch { }
        }

        public void SaveAndClose()
        {
            try { _doc?.MyUModelDocumentObj?.Save(); } catch { }
        }

        // ── Diagram creation — called from SRSES MATLAB wrappers ───────────────

        /// <summary>Create a Use Case diagram from actor and use case name arrays.</summary>
        public string CreateUseCaseDiagram(
            string   title,
            string[] actorNames,
            string[] useCaseNames)
        {
            EnsureDocumentOpen();
            var diagram = new Umodel_UseCase_Diagram(_doc!);
            diagram.CreateUseCaseDiagram(title, actorNames, useCaseNames);
            return title;
        }

        /// <summary>Create a Requirements diagram from parallel string arrays.</summary>
        public string CreateRequirementsDiagram(
            string   title,
            string[] reqIds,
            string[] reqNames,
            string[] reqTexts,
            string[] relClientIds,
            string[] relSupplierIds,
            string[] relTypes)
        {
            EnsureDocumentOpen();
            var diagram = new Umodel_Requirements_Diagram(_doc!);
            diagram.CreateRequirementsDiagram(
                title, reqIds, reqNames, reqTexts,
                relClientIds, relSupplierIds, relTypes);
            return title;
        }

        /// <summary>Create a BDD from parallel string arrays.</summary>
        public string CreateBDD(
            string   title,
            string[] blockNames,
            string[] lineSources,
            string[] lineTargets,
            string[] lineTypes,
            string[] lineLabels,
            string   packageName)
        {
            EnsureDocumentOpen();
            var diagram = new Umodel_BDD_Diagram(_doc!);
            diagram.CreateBDD(title, blockNames, lineSources, lineTargets,
                              lineTypes, lineLabels, packageName);
            return title;
        }

        /// <summary>Create an IBD from parallel string arrays.</summary>
        public string CreateIBD(
            string   title,
            string   contextBlockName,
            string[] partNames,
            string[] partBlockTypes,
            string[] connSrcParts,
            string[] connTgtParts,
            string[] connFlows)
        {
            EnsureDocumentOpen();
            var diagram = new Umodel_IBD_Diagram(_doc!);
            diagram.CreateIBD(title, contextBlockName,
                              partNames, partBlockTypes,
                              connSrcParts, connTgtParts, connFlows);
            return title;
        }

        // ── IDisposable ────────────────────────────────────────────────────────

        public void Dispose()
        {
            if (_disposed) return;
            SaveAndClose();
            _disposed = true;
        }

        // ── Helpers ────────────────────────────────────────────────────────────

        private void EnsureDocumentOpen()
        {
            if (_doc?.MyUModelDocumentObj == null)
                throw new InvalidOperationException(
                    "No UModel project is open. Call OpenOrCreateProject() first.");
        }
    }
}
