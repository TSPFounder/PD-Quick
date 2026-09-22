using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Applications;
//using Word = Microsoft.Office.Interop.Word;


namespace SE_Library
{
    /// <summary>
    /// Represents a document containing a set of requirements.
    /// </summary>
    public class RequirementsDocument :AppDocument
    {
        public enum RequirementsDocType
        {
            Word,
            PDF,
            HTML,
            Excel,
            Markdown,
            Text,
            Other
        }

        public string? DocumentID { get; set; }
        public string? Title { get; set; }
        public string? Version { get; set; }
        public string? Author { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public string? FilePath { get; set; }
       // public Word.Document? WordDocument { get; set; }
        public RequirementsDocType DocumentType { get; set; } = RequirementsDocType.Other;

        /// <summary>
        /// The sections contained within the requirements document.
        /// </summary>
        public List<Section> Sections { get; set; } = new();

        public RequirementsDocument() { }

        public RequirementsDocument(string? documentId, string? title = null, RequirementsDocType docType = RequirementsDocType.Other)
        {
            DocumentID = documentId;
            Title = title;
            DocumentType = docType;
        }

        /// <summary>
        /// Adds a section to the document.
        /// </summary>
        public void AddSection(Section section)
        {
            if (section is null)
                throw new ArgumentNullException(nameof(section));

            if (!Sections.Contains(section))
            {
                Sections.Add(section);
            }
        }

        /// <summary>
        /// Removes a section from the document.
        /// </summary>
        public bool RemoveSection(Section section)
        {
            return section is null ? false : Sections.Remove(section);
        }

        public bool IsValid(out string? reason)
        {
            if (string.IsNullOrWhiteSpace(DocumentID) && string.IsNullOrWhiteSpace(Title))
            {
                reason = "Document must have an ID or Title.";
                return false;
            }

            reason = null;
            return true;
        }

        // -----------------------------
        // File Save Operations
        // -----------------------------

        /// <summary>
        /// Saves the document to a file based on its assigned DocumentType.
        /// </summary>
        public void SaveToFile(string path)
        {
            switch (DocumentType)
            {
                case RequirementsDocType.Word:
                    SaveToWord(path);
                    break;
                case RequirementsDocType.PDF:
                    SaveToPdf(path);
                    break;
                case RequirementsDocType.HTML:
                    SaveToHtml(path);
                    break;
                case RequirementsDocType.Excel:
                    SaveToExcel(path);
                    break;
                case RequirementsDocType.Markdown:
                    SaveToMarkdown(path);
                    break;
                case RequirementsDocType.Text:
                case RequirementsDocType.Other:
                default:
                    SaveToText(path);
                    break;
            }
        }


        private void SaveToWord(string path)
        {
            // Assuming ApplicationLibrary provides a WordDocument or similar class for document generation
            //var wordDoc = new Microsoft.Office.Interop.Word.Document();
            
            //this.WordDocument = new Word.Document();

            this.Title ="Requirements Document";
            /*
            this.AddLineAsParagraph($"Version: {Version}", wordDoc.Sections.First);
            this.AddParagraph($"Author: {Author}");
            wordDoc.AddParagraph(""); // Spacer

            foreach (var section in Sections)
            {
               AddHeading($"{section.SectionNumber} {section.Title}", level: 1);
                
                if (!string.IsNullOrWhiteSpace(section.Description))
                {
                    wordDoc.AddParagraph(section.Description);
                }
            }
            */
           // wordDoc.SaveAs(path);
        }

        private void SaveToPdf(string path)
        {
            // Note: Typically requires a library like iText7, PDFsharp, or similar
            throw new NotImplementedException("Saving to PDF format requires a suitable library (e.g., iText, PDFsharp).");
        }

        private void SaveToExcel(string path)
        {
            // Note: Typically requires EPPlus, ClosedXML, or similar
            throw new NotImplementedException("Saving to Excel format requires a suitable library (e.g., EPPlus, ClosedXML).");
        }

        private void SaveToHtml(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html>");
            sb.AppendLine("<head>");
            sb.AppendLine($"    <title>{Title ?? DocumentID}</title>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine($"    <h1>{Title ?? DocumentID}</h1>");
            sb.AppendLine($"    <p><strong>Version:</strong> {Version}</p>");
            sb.AppendLine($"    <p><strong>Author:</strong> {Author}</p>");
            
            foreach (var section in Sections)
            {
                sb.AppendLine($"    <h2>{section.SectionNumber} {section.Title}</h2>");
                if (!string.IsNullOrWhiteSpace(section.Description))
                {
                    sb.AppendLine($"    <p>{section.Description}</p>");
                }
            }
            
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            File.WriteAllText(path, sb.ToString());
        }

        private void SaveToMarkdown(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# {Title ?? DocumentID}");
            sb.AppendLine($"**Version:** {Version}  ");
            sb.AppendLine($"**Author:** {Author}  ");
            sb.AppendLine();

            foreach (var section in Sections)
            {
                sb.AppendLine($"## {section.SectionNumber} {section.Title}");
                if (!string.IsNullOrWhiteSpace(section.Description))
                {
                    sb.AppendLine(section.Description);
                    sb.AppendLine();
                }
            }

            File.WriteAllText(path, sb.ToString());
        }

        private void SaveToText(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Document: {Title ?? DocumentID}");
            sb.AppendLine($"Version: {Version}");
            sb.AppendLine($"Author: {Author}");
            sb.AppendLine(new string('-', 40));

            foreach (var section in Sections)
            {
                sb.AppendLine($"{section.SectionNumber} {section.Title}");
                if (!string.IsNullOrWhiteSpace(section.Description))
                {
                    sb.AppendLine(section.Description);
                }
                sb.AppendLine();
            }

            File.WriteAllText(path, sb.ToString());
        }
    }
}
