#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library

{
    /// <summary>
    /// A unified systems-engineering work item (requirement, task, CR, risk, etc.)
    /// Modernized, null-safe, property-based, and renamed from DWM_WorkItem.
    /// </summary>
    public class SE_WorkItem
    {
        // ------------------------------------------------------------
        // Classification
        // ------------------------------------------------------------
        public enum WorkItemType
        {
            Epic = 0,
            Feature,
            Requirement,
            Task,
            Bug,
            ChangeRequest,
            Issue,
            Review,
            Risk,
            TestCase,
            Other
        }

        public enum StateEnum
        {
            Proposed = 0,
            Active,
            Ready,
            Resolved,
            Closed
        }

        public enum ReasonEnum
        {
            New = 0,
            Investigate,
            Complete,
            Cancelled,
            Cut,
            Deferred,
            NewTestPlan,
            TestPlanDeactivated,
            TestPlanReactivated,
            Closed
        }

        // ------------------------------------------------------------
        // Constructors
        // ------------------------------------------------------------
        public SE_WorkItem()
        {
            Discussions = new List<string>();
            ChildWorkItems = new List<SE_WorkItem>();
           
        }

        // ------------------------------------------------------------
        // Identification
        // ------------------------------------------------------------

        /// <summary>
        /// Human-readable title or label.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Optional rich-text or markdown description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Optional requirement linkage (e.g. SYS-REQ-123)
        /// </summary>
        public string? RequirementId { get; set; }

        /// <summary>
        /// Version / revision indicator.
        /// </summary>
        public string? Version { get; set; }

        /// <summary>
        /// Back-reference to Azure DevOps, JIRA, or another tracker.
        /// </summary>
        public string? AdoId { get; set; }

        /// <summary>
        /// Categorization type.
        /// </summary>
        public WorkItemType ItemType { get; set; }

        // ------------------------------------------------------------
        // State & workflow
        // ------------------------------------------------------------

        /// <summary>
        /// Current workflow state.
        /// </summary>
        public StateEnum State { get; set; } = StateEnum.Proposed;

        /// <summary>
        /// Textual reason for the state transition.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Iteration or sprint tag.
        /// </summary>
        public string? Iteration { get; set; }

        /// <summary>
        /// Simple priority ranking (1 = highest)
        /// </summary>
        public int Priority { get; set; }

        // ------------------------------------------------------------
        // Effort tracking
        // ------------------------------------------------------------

        /// <summary>
        /// Actual effort spent, in hours (optional).
        /// </summary>
        public float EffortHours { get; set; }

        /// <summary>
        /// Estimated total effort, in hours or story points.
        /// </summary>
        public int EffortEstimate { get; set; }

        /// <summary>
        /// Whether the work item is blocked by another dependency.
        /// </summary>
        public bool IsBlocked { get; set; }

        // ------------------------------------------------------------
        // Collaboration
        // ------------------------------------------------------------

        /// <summary>
        /// The most recent or active discussion entry.
        /// </summary>
        public string? CurrentDiscussion { get; set; }

        /// <summary>
        /// All recorded discussion entries.
        /// </summary>
        public List<string> Discussions { get; }

        // ------------------------------------------------------------
        // Relationships
        // ------------------------------------------------------------

        /// <summary>
        /// Parent or owning work item (if hierarchical).
        /// </summary>
        public SE_WorkItem? ParentWorkItem { get; set; }

        /// <summary>
        /// Child or subordinate work items.
        /// </summary>
        public List<SE_WorkItem> ChildWorkItems { get; }

    }
}

