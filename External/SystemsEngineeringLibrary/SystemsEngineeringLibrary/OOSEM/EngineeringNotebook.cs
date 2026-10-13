#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;

using SE_Library;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Documents
{
    /// <summary>
    /// Represents an engineering notebook, which may be a MATLAB Live Script,
    /// Word document, PDF, HTML notebook, or other document type.
    /// </summary>
    public class EngineeringNotebook : SE_Document
    {
        // --------------------------------------------------------------------
        // Notebook types
        // --------------------------------------------------------------------
        public enum NotebookTypeEnum
        {
            LiveScript = 0,
            Word,
            PDF,
            HTML,
            MuPad,
            Other
        }

        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------
        public EngineeringNotebook()
        {
        }

        // --------------------------------------------------------------------
        // Identification
        // --------------------------------------------------------------------

        /// <summary>
        /// Human-readable name of the notebook.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Version identifier for the notebook.
        /// </summary>
        public string? Version { get; set; }

        // --------------------------------------------------------------------
        // Type / classification
        // --------------------------------------------------------------------

        /// <summary>
        /// The type of notebook (LiveScript, Word, PDF, etc.).
        /// </summary>
        public NotebookTypeEnum NotebookType { get; set; }

        // --------------------------------------------------------------------
        // Owned & owning objects
        // --------------------------------------------------------------------

       
    }
}

