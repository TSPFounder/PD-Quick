using System;
using System.Collections.Generic;


// All UModel COM objects are held as 'dynamic' (IDispatch late binding).
// Casting to strongly-typed UModelLib interfaces fails with E_NOINTERFACE
// against UModel 2026 because the IIDs in UModel.tlb do not match the
// running COM server.

namespace SysML
{
    public class UModelDiagram(UModelDocument myDoc)
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //  ************************************************************
        #region
        #endregion
        //  *****************************************************************************************


        //  ****************************************************************************************
        //  INITIALIZATIONS
        //  ************************************************************
        #region
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //  ************************************************************
        #region
        public enum SysML_DiagramTypeEnum
        {
            Package = 0,
            BDD,
            IBD,
            Parametric,
            Activity,
            StateMachine,
            Sequence,
            UseCase,
            Requirements
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  UMODELDIAGRAM CONSTRUCTOR
        //  ************************************************************
        #region
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //  ************************************************************
        #region
        /// <summary>The UModelDocument that owns this diagram.</summary>
        public UModelDocument MyDoc { get; } = myDoc ?? throw new ArgumentNullException(nameof(myDoc));

        /// <summary>
        /// The currently active diagram window — dynamic so COM calls go via IDispatch.
        /// </summary>
        public dynamic? MyActiveDiagram { get; } = myDoc?.MyUModelDocumentObj?.ActiveDiagramWindow;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //  ************************************************************
        #region
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //  ************************************************************
        #region
        #endregion
        //  *****************************************************************************************
    }
}
