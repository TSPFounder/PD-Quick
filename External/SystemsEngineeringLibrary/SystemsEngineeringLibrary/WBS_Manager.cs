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
    /// Manages Work Breakdown Structures (WBS) and their associated Excel workbooks.
    /// </summary>
    public class WBS_Manager
    {
        // ------------------------------------------------------------
        // Fields
        // ------------------------------------------------------------

        private bool _workbookOpen;

       
        // Systems
        private SE_System? _currentSystem;
        private List<SE_System> _systems = new();

        // WBS
        private WorkBreakdownStructure? _currentWbs;
        private List<WorkBreakdownStructure> _wbsList = new();

        
        // ------------------------------------------------------------
        // Constructor
        // ------------------------------------------------------------

        public WBS_Manager()
        {
            
        }

        // ------------------------------------------------------------
        // Properties
        // ------------------------------------------------------------

        /// <summary>
        /// True if a WBS workbook is currently open.
        /// </summary>
        public bool WorkbookOpen
        {
            get => _workbookOpen;
            set => _workbookOpen = value;
        }

        /// <summary>
        /// The current work breakdown structure.
        /// </summary>
        public WorkBreakdownStructure? CurrentWBS
        {
            get => _currentWbs;
            set => _currentWbs = value;
        }

        /// <summary>
        /// All WBS instances managed by this manager.
        /// </summary>
        public List<WorkBreakdownStructure> MyWBSes
        {
            get => _wbsList;
            set => _wbsList = value ?? new List<WorkBreakdownStructure>();
        }
        
        // ------------------------------------------------------------
        // Methods
        // ------------------------------------------------------------

        
        
    }
}

