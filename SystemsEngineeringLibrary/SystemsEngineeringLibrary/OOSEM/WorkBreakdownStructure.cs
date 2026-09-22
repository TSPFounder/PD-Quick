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
    /// Represents a Work Breakdown Structure (WBS), aggregating mission elements
    /// and the manager responsible for overseeing WBS content.
    /// </summary>
    public class WorkBreakdownStructure
    {
        // -----------------------------
        // Constructors
        // -----------------------------
        public WorkBreakdownStructure(string name, string version, string path)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Version = version ?? throw new ArgumentNullException(nameof(version));
            Path = path ?? throw new ArgumentNullException(nameof(path));

            Elements = new List<MissionElement>();
        }

        // -----------------------------
        // Properties
        // -----------------------------

        /// <summary>
        /// Human-readable WBS name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// WBS version identifier.
        /// </summary>
        public string Version { get; }

        /// <summary>
        /// File system path to WBS storage location.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// The system owning or associated with this WBS.
        /// </summary>
        public SE_System? System { get; set; }

        /// <summary>
        /// The manager orchestrating WBS elements.
        /// </summary>
        public WBS_Manager? Manager { get; set; }

        /// <summary>
        /// External Excel interface used to manipulate workbooks. Encapsulated for unit testability.
        /// </summary>
        public IWorkbookProvider? WorkbookProvider { get; set; }

        /// <summary>
        /// Mission element currently in focus.
        /// </summary>
        public MissionElement? CurrentElement { get; set; }

        /// <summary>
        /// Structural list of WBS mission elements.
        /// </summary>
        public List<MissionElement> Elements { get; }

        /// <summary>
        /// The work breakdown control account level (e.g., WBS Level 3 or 4).
        /// </summary>
        public int ControlAccountLevel { get; set; }

        // -----------------------------
        // Methods
        // -----------------------------

        /// <summary>
        /// Creates a new WBS workbook using the configured <see cref="IWorkbookProvider"/>.
        /// </summary>
        /// <returns>The initialized workbook instance.</returns>
        /// <exception cref="InvalidOperationException">If no <see cref="WorkbookProvider"/> is configured.</exception>
        public object CreateWorkbook()
        {
            if (WorkbookProvider == null)
                throw new InvalidOperationException("WorkbookProvider must be configured before creating a new workbook.");

            return WorkbookProvider.CreateWorkbook();
        }
    }

    /// <summary>
    /// Represents a generic external workbook provider responsible for creating Excel workbooks.
    /// </summary>
    public interface IWorkbookProvider
    {
        /// <summary>
        /// Creates a new workbook instance.
        /// </summary>
        object CreateWorkbook();
    }
}

