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
    /// Systems-engineering document wrapper for Word-based (or related) documents.
    /// Refactored from DWM_Document and renamed to SE_Document.
    /// </summary>
    public class SE_Document
    {
        // --------------------------------------------------------------------
        // Enums
        // --------------------------------------------------------------------

        public enum DocumentFileTypeEnum
        {
            Word = 0,
            PDF,
            HTML,
            Other
        }

        public enum DocumentTypeEnum
        {
            Plan = 0,
            Report,
            Notebook,
            Presentation,
            DatabaseDesignDescription,
            SystemDesignDescription,
            SoftwareDesignDescription,
            AnalysisOfAlternative,
            Requirements,
            Specification,
            Concepts,
            Manuals,
            Process,
            Drawing,
            Other
        }

        public enum Status
        {
            Working = 0,
            Complete,
            Reworking,
            Approved,
            Obsolete
        }

        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------

        public SE_Document()
        {
            Figures = new List<SE_Figure>();
            RevisionTable = new SE_Table("Revision Table");            
            Tables = new List<SE_Table>();
           
        }

        // --------------------------------------------------------------------
        // Identification & metadata
        // --------------------------------------------------------------------

        /// <summary>
        /// Document title.
        /// </summary>
        public string? Title { get; set; }

        /// <summary>
        /// Optional subtitle.
        /// </summary>
        public string? SubTitle { get; set; }

        /// <summary>
        /// File system path or URI.
        /// </summary>
        public string? Path { get; set; }

        /// <summary>
        /// Revision identifier (e.g., "A", "1.0").
        /// </summary>
        public string? Revision { get; set; }

        /// <summary>
        /// Document type (plan, report, SDD, etc.).
        /// </summary>
        public DocumentTypeEnum DocumentType { get; set; }

        /// <summary>
        /// Underlying file type (Word, PDF, etc.).
        /// </summary>
        public DocumentFileTypeEnum FileType { get; set; }

        /// <summary>
        /// Current lifecycle status.
        /// </summary>
        public Status DocumentStatus { get; set; } = Status.Working;

        /// <summary>
        /// Last revision date.
        /// </summary>
        public DateTime RevisionDate { get; set; }

        /*
        // --------------------------------------------------------------------
        // Word interop objects
        // --------------------------------------------------------------------

        /// <summary>
        /// Backing Word document, if any.
        /// </summary>
        public Word.Document? WordDocument { get; set; }

        /// <summary>
        /// Current subdocument (when working with master docs).
        /// </summary>
        public Word.Subdocument? CurrentSubDocument { get; set; }

        /// <summary>
        /// All subdocuments in the master document.
        /// </summary>
        public List<Word.Subdocument> SubDocuments { get; }

        /// <summary>
        /// Currently selected bookmark.
        /// </summary>
        public Word.Bookmark? CurrentBookmark { get; set; }

        /// <summary>
        /// All bookmarks in the document.
        /// </summary>
        public List<Word.Bookmark> Bookmarks { get; }

        /// <summary>
        /// Currently selected section.
        /// </summary>
        public Word.Section? CurrentSection { get; set; }

        /// <summary>
        /// All sections in the document.
        /// </summary>
        public List<Word.Section> Sections { get; }

        /// <summary>
        /// Currently selected paragraph.
        /// </summary>
        public Word.Paragraph? CurrentParagraph { get; set; }

        /// <summary>
        /// All paragraphs in the document.
        /// </summary>
        public List<Word.Paragraph> Paragraphs { get; }

        /// <summary>
        /// Currently active Word list.
        /// </summary>
        public Word.List? CurrentList { get; set; }

        /// <summary>
        /// All Word lists in the document.
        /// </summary>
        public List<Word.List> Lists { get; }

        /// <summary>
        /// Currently selected reference / source.
        /// </summary>
        public Word.Source? CurrentSource { get; set; }

        /// <summary>
        /// Bibliographic references associated with the document.
        /// </summary>
        public List<Word.Source> Sources { get; }
        */

        // --------------------------------------------------------------------
        // DWM-specific objects (figures, diagrams, tables)
        // --------------------------------------------------------------------

        /// <summary>
        /// Currently active figure.
        /// </summary>
        public SE_Figure? CurrentFigure { get; set; }

        /// <summary>
        /// All figures in the document.
        /// </summary>
        public List<SE_Figure> Figures { get; }

        
        /// <summary>
        /// Revision history table.
        /// </summary>
        public SE_Table RevisionTable { get; set; }

        /// <summary>
        /// All DWM tables.
        /// </summary>
        public List<SE_Table> Tables { get; }

        // --------------------------------------------------------------------
        // People
        // --------------------------------------------------------------------

        /// <summary>
        /// Primary author of the document.
        /// </summary>
        public Person? Author { get; set; }

        /// <summary>
        /// Approver (e.g., lead engineer, manager).
        /// </summary>
        public Person? Approver { get; set; }
    }
}
