#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using SE_Library;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Documents
{
    /// <summary>
    /// Represents an engineering change order (ECO) associated with CAD models,
    /// design updates, and stakeholder approval workflows.
    /// </summary>
    public class CAD_ChangeOrder : SE_WorkItem
    {
        // ------------------------------------------------------------------------
        // Constructors
        // ------------------------------------------------------------------------
        public CAD_ChangeOrder()
        {
            ChangedParts = new List<CAD_Part>();
            Approvers = new List<SE_Stakeholder>();
        }

        // ------------------------------------------------------------------------
        // Identification
        // ------------------------------------------------------------------------

        /// <summary>
        /// User-visible name of this change order.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Internal change order identifier.
        /// </summary>
        public string? ID { get; set; }

        /// <summary>
        /// Summary of the requested change.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Corresponding Azure DevOps work item ID.
        /// </summary>
        public string? AdoId { get; set; }

        // ------------------------------------------------------------------------
        // Change Order Status
        // ------------------------------------------------------------------------

        public enum ChangeOrderStatus
        {
            UnderReview = 0,
            Approved,
            Rejected,
            Implemented,
            Other
        }

        public ChangeOrderStatus Status { get; set; } = ChangeOrderStatus.UnderReview;

        // ------------------------------------------------------------------------
        // Relationships
        // ------------------------------------------------------------------------

        /// <summary>
        /// Parent change request this order is derived from.
        /// </summary>
        public CAD_ChangeRequest? ChangeRequest { get; set; }

        /// <summary>
        /// The design package this change order applies to.
        /// </summary>
        public SE_Design? Design { get; set; }

        /// <summary>
        /// The currently selected part being edited.
        /// </summary>
        public CAD_Part? CurrentChangedPart { get; set; }

        /// <summary>
        /// All parts affected by this change order.
        /// </summary>
        public List<CAD_Part> ChangedParts { get; set; }

        /// <summary>
        /// Collection of Approvers
        /// </summary>
        public List<SE_Stakeholder> Approvers { get; set; }

    }
}
