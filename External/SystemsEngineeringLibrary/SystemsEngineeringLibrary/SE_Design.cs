#nullable enable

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
    /// Systems Engineering design container class — formerly DWM_Design.
    /// Holds CAD models, notebooks, change orders, and design documents.
    /// </summary>
    public class SE_Design
    {
        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------
        public SE_Design()
        {
            CAD_Models = new List<CAD_Model>();
            MyLiveScripts = new List<EngineeringNotebook>();
            MyChangeOrders = new List<CAD_ChangeOrder>();
            DesignTable = new SE_Table("Design Table");
        }

        // --------------------------------------------------------------------
        // Identification
        // --------------------------------------------------------------------

        /// <summary>
        /// Design name.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Version identifier.
        /// </summary>
        public string? Version { get; set; }

        // --------------------------------------------------------------------
        // Engineering Notebooks
        // --------------------------------------------------------------------

        /// <summary>
        /// The active engineering notebook (live script).
        /// </summary>
        public EngineeringNotebook? CurrentLiveScript { get; set; }

        /// <summary>
        /// All notebooks associated with this design.
        /// </summary>
        public List<EngineeringNotebook> MyLiveScripts { get; }

        // --------------------------------------------------------------------
        // CAD Models
        // --------------------------------------------------------------------

        /// <summary>
        /// Currently selected CAD model.
        /// </summary>
        public CAD_Model? CurrentCAD_Model { get; set; }

        /// <summary>
        /// All CAD models associated with the design.
        /// </summary>
        public List<CAD_Model> CAD_Models { get;  }

        // --------------------------------------------------------------------
        // Engineering Change Orders
        // --------------------------------------------------------------------

        /// <summary>
        /// Current CAD change order in focus.
        /// </summary>
        public CAD_ChangeOrder? CurrentChangeOrder { get; set; }

        /// <summary>
        /// List of change orders associated with this design.
        /// </summary>
        public List<CAD_ChangeOrder> MyChangeOrders { get; }

        // --------------------------------------------------------------------
        // System Design Documentation
        // --------------------------------------------------------------------

        /// <summary>
        /// System Design Document (hardware / integrated system).
        /// </summary>
        public SE_DesignDescription? SDD { get; set; }

        /// <summary>
        /// Software Design Description (private — internal use).
        /// </summary>
        private SE_DesignDescription? SwDD { get; set; }

        /// <summary>
        ///  Design Table
        /// </summary>
        private SE_Table? DesignTable { get; set; }
    }
}
