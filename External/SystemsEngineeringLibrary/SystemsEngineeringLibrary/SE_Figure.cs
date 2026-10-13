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
    /// Systems engineering figure object (image, table, diagram, etc.).
    /// Refactored from DWM_Figure and renamed to SE_Figure.
    /// </summary>
    public class SE_Figure
    {
        // --------------------------------------------------------------------
        // Enums
        // --------------------------------------------------------------------

        public enum FigureTypeEnum
        {
            Image = 0,
            Table,
            Diagram,
            Video,
            Two_D_Plot,
            Three_D_Plot,
            Three_D_Model,
            SmartArt,
            Spreadsheet,
            Other
        }

        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------

        public SE_Figure()
        {
            Tables = new List<SE_Table>();
        }

        // --------------------------------------------------------------------
        // Identification
        // --------------------------------------------------------------------

        /// <summary>
        /// Human-readable figure name.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Unique identifier (e.g., "Fig-3.2").
        /// </summary>
        public string? ID { get; set; }

        // --------------------------------------------------------------------
        // Definition
        // --------------------------------------------------------------------

        /// <summary>
        /// Type of figure content (image, table, diagram, etc.).
        /// </summary>
        public FigureTypeEnum FigureType { get; set; }

        // --------------------------------------------------------------------
        // Owned & owning objects
        // --------------------------------------------------------------------

       

        /// <summary>
        /// Currently active table representation.
        /// </summary>
        public SE_Table? CurrentTable { get; set; }

        /// <summary>
        /// All tables associated with this figure.
        /// </summary>
        public List<SE_Table> Tables { get; }
    }
}

