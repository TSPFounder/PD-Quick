#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System;
using System.Collections.Generic;

using Mathematics;

using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// General-purpose requirement entity with lightweight links to verification artifacts,
    /// traceability to mission/use-case, and “Given/When/Then” behavior framing.
    /// </summary>
    public class Requirement 
    {
        // -----------------------------
        // Types
        // -----------------------------
        public enum RequirementTypeEnum
        {
            Mission = 0,
            Functional,
            Constraint,
            Environment,
            Interface,
            Performance,
            Physical,
            Cost,
            Other
        }

        public enum SystemTypeEnum
        {
            Hardware,
            Software,
            Data,
            Other
        }

        // -----------------------------
        // Construction
        // -----------------------------
        public Requirement()
        {
            MyType = RequirementTypeEnum.Other;
            /*
            MyTasks = new List<DWM_Task>();
            MyAnalyses = new List<DWM_Analysis>();
            MyInspections = new List<DWM_Inspection>();
            MyTests = new List<DWM_Test>();
            MyDemos = new List<DWM_Demo>();

            */
        }

        public Requirement(string? requirementId, string? name = null, RequirementTypeEnum type = RequirementTypeEnum.Other)
            : this()
        {
            RequirementId = requirementId;
            Name = name;
            MyType = type;
        }

        // -----------------------------
        // Identification & metadata
        // -----------------------------
        public string? Name { get; set; }
        public string? RequirementId { get; set; }
        public string? Version { get; set; }

        /// <summary>External tracker identifier (e.g., Azure DevOps ID).</summary>
        public string? AdoId { get; set; }

        // -----------------------------
        // Classification
        // -----------------------------
        public RequirementTypeEnum MyType { get; set; }
        public SystemTypeEnum SystemType { get; set; } = SystemTypeEnum.Other;

        // -----------------------------
        // Behavior (Gherkin-style framing)
        // -----------------------------
        public string? Given { get; set; }
        public string? When { get; set; }
        public string? Then { get; set; }

        // -----------------------------
        // Ownership / relationships
        // -----------------------------
        /*
        public Mission? MyMission { get; set; }
        public UseCase? MyUseCase { get; set; }

        // -----------------------------
        // Verification & Validation
        // -----------------------------
        public DWM_Task? CurrentTask { get; set; }
        public List<DWM_Task> MyTasks { get; set; }

        public DWM_Analysis? CurrentAnalysis { get; set; }
        public List<DWM_Analysis> MyAnalyses { get; set; }

        public DWM_Test? CurrentTest { get; set; }
        public List<DWM_Test> MyTests { get; set; }

        public DWM_Inspection? CurrentInspection { get; set; }
        public List<DWM_Inspection> MyInspections { get; set; }

        public DWM_Demo? CurrentDemo { get; set; }
        public List<DWM_Demo> MyDemos { get; set; }

       

        /// <summary>System and/or component that satisfies this requirement (optional).</summary>
        public DWM_System? SatisfyingSystem { get; set; }
        public DWM_Component? SatisfyingComponent { get; set; }

        */

        // -----------------------------
        // Helpers
        // -----------------------------
        /// <summary>
        /// Minimal sanity check: a requirement should have at least an ID or a Name.
        /// </summary>
        public bool IsValid(out string? reason)
        {
            if (string.IsNullOrWhiteSpace(RequirementId) && string.IsNullOrWhiteSpace(Name))
            {
                reason = "Requirement must have an ID or a Name.";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary>
        /// Returns a compact Gherkin-style line if all three parts are present; otherwise empty.
        /// </summary>
        public string ToGivenWhenThen()
        {
            if (string.IsNullOrWhiteSpace(Given) ||
                string.IsNullOrWhiteSpace(When) ||
                string.IsNullOrWhiteSpace(Then))
            {
                return string.Empty;
            }

            return $"Given {Given}, when {When}, then {Then}.";
        }
    }
}

