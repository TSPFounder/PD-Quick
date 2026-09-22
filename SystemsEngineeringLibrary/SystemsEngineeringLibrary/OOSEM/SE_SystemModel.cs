#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Aggregates a system's multi-disciplinary models (CAD, FEA, Simulink, SysML, etc.)
    /// and provides typed accessors plus safe collection helpers.
    /// </summary>
    public class SE_SystemModel
    {
        // -----------------------------
        // Enums
        // -----------------------------
        public enum ModelTypeEnum
        {
            Simulink = 0,
            Simscape,
            Stateflow,
            CAD,
            GOTS,
            FEA,
            SysML,
            UML,
            Other
        }

        // -----------------------------
        // Backing stores
        // -----------------------------
        private readonly List<CAD_Model> _cadModels = new();
        

        // -----------------------------
        // Construction
        // -----------------------------
        public SE_SystemModel() { }

        

        // -----------------------------
        // Identity & high-level metadata
        // -----------------------------
        /// <summary>Optional Work Breakdown Structure context for this model set.</summary>
        public WorkBreakdownStructure? Wbs { get; set; }

        /// <summary>Primary model type focus for this container (informational).</summary>
        public ModelTypeEnum SystemModelType { get; set; } = ModelTypeEnum.Other;


        // -----------------------------
        // Owned & owning objects
        // -----------------------------
        
        /// <summary>
        /// The active change order associated with this system model.
        /// </summary>
        public CAD_ChangeOrder? ActiveChangeOrder { get; set; }

        /// <summary>
        /// The active change request associated with this system model.
        /// </summary>
        public CAD_ChangeRequest? ActiveChangeRequest { get; set; }

        // -----------------------------
        // Model collections (read-only)
        // -----------------------------
        public IReadOnlyList<CAD_Model> CADModels => _cadModels;
        
        // -----------------------------
        // Collection helpers
        // -----------------------------

        public void AddCADModel(CAD_Model model)
        {
            if (model is null) throw new ArgumentNullException(nameof(model));
            if (!_cadModels.Contains(model))
                _cadModels.Add(model);
        }

        public bool RemoveCADModel(CAD_Model model) =>
            model is not null && _cadModels.Remove(model);

        
        /// <summary>
        /// Removes all model associations and clears the current SysML selection.
        /// </summary>
        public void ClearAll()
        {            
            _cadModels.Clear();
           
        }
        
    }
}
