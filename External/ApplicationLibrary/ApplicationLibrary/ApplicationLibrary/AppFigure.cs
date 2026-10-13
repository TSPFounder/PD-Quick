using System;
using System.Collections.Generic;
using SE_Library;
using Word = Microsoft.Office.Interop.Word;

namespace Applications
{
    public class AppFigure
    {
        private readonly List<AppDiagram> _diagrams = new();
        private readonly List<SE_Table> _tables = new();

        public string Name { get; set; } = string.Empty;

        public string ID { get; set; } = Guid.NewGuid().ToString("N");

        public string Caption { get; set; } = string.Empty;

        public FigureTypeEnum FigureType { get; set; } = FigureTypeEnum.Image;

        public AppImage? MyImage { get; private set; }

        public Word.Document? MyWordDoc { get; private set; }

        public AppDiagram? CurrentDiagram { get; private set; }

        public IReadOnlyList<AppDiagram> MyDiagrams => _diagrams;

        public SE_Table? CurrentTable { get; private set; }

        public IReadOnlyList<SE_Table> MyTables => _tables;

        public bool HasVisualContent => MyImage is not null || _diagrams.Count > 0 || _tables.Count > 0;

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

        public void AttachImage(AppImage image)
        {
            ArgumentNullException.ThrowIfNull(image);
            MyImage = image;
        }

        public void AttachWordDocument(Word.Document? document) => MyWordDoc = document;

        public void AddDiagram(AppDiagram diagram, bool setCurrent = true)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            _diagrams.Add(diagram);
            if (setCurrent)
            {
                CurrentDiagram = diagram;
            }
        }

        public void AddTable(SE_Table table, bool setCurrent = true)
        {
            ArgumentNullException.ThrowIfNull(table);
            _tables.Add(table);
            if (setCurrent)
            {
                CurrentTable = table;
            }
        }

        public void ClearAssociations()
        {
            _diagrams.Clear();
            _tables.Clear();
            CurrentDiagram = null;
            CurrentTable = null;
        }
    }
}
