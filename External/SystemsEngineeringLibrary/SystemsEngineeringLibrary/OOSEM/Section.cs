using System;
using System.Collections.Generic;

namespace SE_Library
{
    /// <summary>
    /// Represents a section within a document, which can map to top-level Work Breakdown Structure (WBS) elements.
    /// </summary>
    public class Section
    {
        // -----------------------------
        // Properties
        // -----------------------------
        public string? SectionID { get; set; }
        public string? SectionNumber { get; set; }
        public string? Title { get; set; }
        public string? Description { get; set; }
        
        /// <summary>
        /// Top-level Work Breakdown Structure (WBS) elements or codes associated with this section.
        /// </summary>
        public List<string> TopLevelWBSElements { get; set; } = new();

        /// <summary>
        /// Child subsections contained within this section.
        /// </summary>
        public List<Section> SubSections { get; set; } = new();

        // -----------------------------
        // Constructors
        // -----------------------------
        public Section() { }

        public Section(string? sectionId, string? title = null, string? sectionNumber = null)
        {
            SectionID = sectionId;
            Title = title;
            SectionNumber = sectionNumber;
        }

        // -----------------------------
        // Methods
        // -----------------------------
        
        /// <summary>
        /// Adds a WBS element to this section.
        /// </summary>
        public void AddWBSElement(string wbsElement)
        {
            if (!string.IsNullOrWhiteSpace(wbsElement) && !TopLevelWBSElements.Contains(wbsElement))
            {
                TopLevelWBSElements.Add(wbsElement);
            }
        }

        /// <summary>
        /// Removes a WBS element from this section.
        /// </summary>
        public bool RemoveWBSElement(string wbsElement)
        {
            return TopLevelWBSElements.Remove(wbsElement);
        }

        /// <summary>
        /// Adds a nested subsection.
        /// </summary>
        public void AddSubSection(Section subSection)
        {
            if (subSection is null)
                throw new ArgumentNullException(nameof(subSection));

            if (!SubSections.Contains(subSection))
            {
                SubSections.Add(subSection);
            }
        }

        /// <summary>
        /// Checks whether this section is valid.
        /// </summary>
        public bool IsValid(out string? reason)
        {
            if (string.IsNullOrWhiteSpace(SectionID) && string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(SectionNumber))
            {
                reason = "Section must have an ID, Section Number, or Title.";
                return false;
            }

            reason = null;
            return true;
        }
    }
}
