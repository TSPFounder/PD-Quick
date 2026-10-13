using System;
using System.Collections.Generic;
using SE_Library;
using Word = Microsoft.Office.Interop.Word;

namespace Applications
{
    public class AppDocument : AppFile
    {
        private readonly List<Word.Subdocument> _wordSubdocuments = new();
        private readonly List<Word.Bookmark> _wordBookmarks = new();
        private readonly List<Word.Section> _wordSections = new();
        private readonly List<Word.Paragraph> _wordParagraphs = new();
        private readonly List<Word.List> _wordLists = new();
        private readonly List<AppSource> _sources = new();
        private readonly List<AppFigure> _figures = new();
        private readonly List<AppDiagram> _diagrams = new();
        private readonly List<SE_Table> _tables = new();
        private readonly List<AppImage> _images = new();

        public AppDocument()
        {
            MyRevisionTable = new SE_Table("Revision Table");
            RevisionDate = DateTime.UtcNow;
        }

        public string Title { get; set; } = string.Empty;

        public string SubTitle { get; set; } = string.Empty;

        public string Revision { get; private set; } = "0";

        public DocumentTypeEnum DocumentType { get; set; } = DocumentTypeEnum.Other;

        public DocumentFileTypeEnum FileType { get; set; } = DocumentFileTypeEnum.Word;

        public Status CurrentStatus { get; private set; } = Status.Working;

        public DateTime RevisionDate { get; private set; }

        public Word.Document? WordDocument { get; set; }

        public Word.Subdocument? CurrentSubDocument { get; private set; }

        public Word.Bookmark? CurrentBookmark { get; private set; }

        public Word.Section? CurrentSection { get; private set; }

        public Word.Paragraph? CurrentParagraph { get; private set; }

        public Word.List? CurrentList { get; private set; }

        public AppSource? CurrentSource { get; private set; }

        public AppFigure? CurrentFigure { get; private set; }

        public AppDiagram? CurrentDiagram { get; private set; }

        public AppImage? CurrentImage { get; private set; }

        public SE_Table MyRevisionTable { get; }

        public IReadOnlyList<Word.Subdocument> WordSubdocuments => _wordSubdocuments;

        public IReadOnlyList<Word.Bookmark> WordBookmarks => _wordBookmarks;

        public IReadOnlyList<Word.Section> WordSections => _wordSections;

        public IReadOnlyList<Word.Paragraph> WordParagraphs => _wordParagraphs;

        public IReadOnlyList<Word.List> WordLists => _wordLists;

        public IReadOnlyList<AppSource> Sources => _sources;

        public IReadOnlyList<AppFigure> Figures => _figures;

        public IReadOnlyList<AppDiagram> Diagrams => _diagrams;

        public IReadOnlyList<SE_Table> Tables => _tables;

        public IReadOnlyList<AppImage> Images => _images;

        public Person? Author { get; set; }

        public Person? Approver { get; private set; }

        public bool IsApproved => CurrentStatus == Status.Approved;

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

        public void AttachWordDocument(Word.Document? document) => WordDocument = document;

        public void TrackSubdocument(Word.Subdocument subdocument)
        {
            ArgumentNullException.ThrowIfNull(subdocument);

            _wordSubdocuments.Add(subdocument);
            CurrentSubDocument = subdocument;
        }

        public void TrackBookmark(Word.Bookmark bookmark)
        {
            ArgumentNullException.ThrowIfNull(bookmark);

            _wordBookmarks.Add(bookmark);
            CurrentBookmark = bookmark;
        }

        public void TrackSection(Word.Section section)
        {
            ArgumentNullException.ThrowIfNull(section);

            _wordSections.Add(section);
            CurrentSection = section;
        }

        public void TrackParagraph(Word.Paragraph paragraph)
        {
            ArgumentNullException.ThrowIfNull(paragraph);

            _wordParagraphs.Add(paragraph);
            CurrentParagraph = paragraph;
        }

        public Word.Paragraph AddLineAsParagraph(string text, Word.Section? section = null)
        {
            ArgumentNullException.ThrowIfNull(text);

            var targetSection = section ?? CurrentSection;
            if (targetSection == null)
            {
                throw new InvalidOperationException("No target section provided and CurrentSection is null.");
            }

            Word.Range range = targetSection.Range;
            
            // Collapse the range to the end so we append rather than overwrite
            range.Collapse(Word.WdCollapseDirection.wdCollapseEnd);
            
            // Insert the text and add a paragraph mark after it
            range.Text = text;
            range.InsertParagraphAfter();

            // Interop collections are 1-indexed; get the paragraph we just created in this range
            Word.Paragraph newParagraph = range.Paragraphs[1];
            
            TrackParagraph(newParagraph);
            
            return newParagraph;
        }

        public void TrackList(Word.List list)
        {
            ArgumentNullException.ThrowIfNull(list);

            _wordLists.Add(list);
            CurrentList = list;
        }

        public void AddSource(AppSource source, bool setCurrent = true)
        {
            ArgumentNullException.ThrowIfNull(source);

            _sources.Add(source);
            if (setCurrent)
            {
                CurrentSource = source;
            }
        }

        public void AddFigure(AppFigure figure, bool setCurrent = true)
        {
            ArgumentNullException.ThrowIfNull(figure);

            _figures.Add(figure);
            if (setCurrent)
            {
                CurrentFigure = figure;
            }
        }

        public void AddDiagram(AppDiagram diagram, bool setCurrent = true)
        {
            ArgumentNullException.ThrowIfNull(diagram);

            _diagrams.Add(diagram);
            if (setCurrent)
            {
                CurrentDiagram = diagram;
            }
        }

        public void AddTable(SE_Table table)
        {
            ArgumentNullException.ThrowIfNull(table);

            _tables.Add(table);
        }

        public void AddImage(AppImage image, bool setCurrent = true)
        {
            ArgumentNullException.ThrowIfNull(image);

            _images.Add(image);
            if (setCurrent)
            {
                CurrentImage = image;
            }
        }

        public void UpdateRevision(string revision, Status newStatus)
        {
            if (string.IsNullOrWhiteSpace(revision))
            {
                throw new ArgumentException("Revision must contain a value.", nameof(revision));
            }

            Revision = revision;
            RevisionDate = DateTime.UtcNow;
            CurrentStatus = newStatus;
        }

        public void MarkApproved(Person approver)
        {
            ArgumentNullException.ThrowIfNull(approver);

            Approver = approver;
            CurrentStatus = Status.Approved;
        }

        public void ResetWordArtifacts()
        {
            _wordSubdocuments.Clear();
            _wordBookmarks.Clear();
            _wordSections.Clear();
            _wordParagraphs.Clear();
            _wordLists.Clear();
            CurrentSubDocument = null;
            CurrentBookmark = null;
            CurrentSection = null;
            CurrentParagraph = null;
            CurrentList = null;
        }
    }
}
