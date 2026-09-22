using System;
using System.Collections.Generic;

// Note: UModelLib strongly-typed interfaces (IApplication, IDocument, etc.) cannot be
// used for QueryInterface casts against UModel 2026 — the IIDs in UModel.tlb do not
// match those the running COM server advertises.  All COM objects are held as 'dynamic'
// so calls go through IDispatch (late binding), which UModel fully supports.
//
// UModelDocument does NOT inherit from AppDocument — AppDocument pulls in
// Microsoft.Office.Interop.Word which is unrelated to UModel and breaks
// MATLAB's NET.addAssembly when Word interop DLLs are not present.

namespace SysML
{
    public class UModelDocument
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        //
        //  Identification

        //
        //  Data

        //
        //  Owned & Owning Objects
        #endregion
        //  *****************************************************************************************


        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  UMODELDOCUMENT CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public UModelDocument(UModelApp myApp)
        {
            MyUModelApp = myApp ?? throw new ArgumentNullException(nameof(myApp));
            MyUModelDocumentObj = myApp.CurrentApplication?.ActiveDocument;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Owned & Owning Objects
        //
        //  My UModel App
        public UModelApp MyUModelApp { get; }

        //  My UModel Document Object — dynamic so COM calls go via IDispatch.
        public dynamic? MyUModelDocumentObj { get; set; }

        //  My UModel Diagrams
        public UModelDiagram? CurrentUModelDiagram { get; set; }

        public List<UModelDiagram> MyUModelDiagrams { get; } = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region

        /// <summary>
        /// Demo method — creates a minimal SysML BDD in the active document.
        /// Uses dynamic throughout because strongly-typed IUMLGui* casts fail
        /// against UModel 2026 (IID mismatch in UModel.tlb).
        /// </summary>
        public void CreateAircraftSysMLBDD()
        {
            // Reuse the already-running UModel instance — never create a second one.
            dynamic uiApp = MyUModelApp.CurrentApplication
                ?? throw new InvalidOperationException("UModel application is not open.");

            dynamic document = uiApp.ActiveDocument;
            if (document == null) return;

            dynamic bddDiagram = document.GuiRoot.InsertOwnedDiagramAt(
                0, document.RootPackage, "SysML Block Definition Diagram");

            dynamic wnd = document.OpenDiagram(bddDiagram);

            dynamic rootPackage = document.RootPackage;
            rootPackage.InsertPackagedElementAt(1, "Package");
            rootPackage.Name = "AircraftDesign";

            dynamic aircraft = bddDiagram.AddUMLElement("Block", 60, 20);
            dynamic wing     = bddDiagram.AddUMLElement("Block", 10, 30);

            dynamic line = wnd.Diagram.AddUMLLineElement("Association", aircraft, wing);

            aircraft.SetRect(60, 20, 120, 80);

            Console.WriteLine("SysML BDD for Aircraft created successfully.");
        }

        // Helper method to apply the <<block>> stereotype required for SysML
        private static void ApplyBlockStereotype(dynamic element)
        {
            // SysML profiles must be loaded in the UModel project for this to work
            // element.ApplyStereotype("block");
        }

        public static void ReverseEngineerAndCreateSequenceDiagram(
            dynamic application, dynamic operation)
        {
            dynamic dialog = application.Dialogs.GenerateSequenceDiagramDlg;

            dialog.ShowEmptyCombinedFragments          = false;
            dialog.UseDedicatedLineForStaticCalls      = true;
            dialog.ShowCodeOfMessagesDisplayedDirectlyBelow = true;
            dialog.ShowCodeInNotes                     = true;
            dialog.ShowDialog                          = true;

            application.ActiveDocument.GenerateSequenceDiagram(dialog, operation);
        }

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************
    }
}
