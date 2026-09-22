#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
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
    /// Lightweight table holder that wraps a <see cref="DataTable"/> and tracks
    /// table metadata (IDs, figure numbers, read directions, etc.).
    /// </summary>
    public class SE_Table
    {
        // -----------------------------
        // Types
        // -----------------------------
        public enum TableType
        {
            Database = 0,
            Excel,
            SharePoint,
            Design,
            BoM,
            TraceabilityMatrix, // fixed spelling
            TableOfFigures,
            TableOfTables,
            RevisionTable,
            HoQ,
            AllocationTable,
            Glossary,
            Other
        }

        // -----------------------------
        // Backing fields
        // -----------------------------
        private readonly List<int> _figureNumbers = new();
        private readonly List<SE_TableRow> _rows = new();
        private readonly List<SE_TableColumn> _columns = new();

        // -----------------------------
        // Construction
        // -----------------------------
        public SE_Table(string name)
        {
            Name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("Name is required.", nameof(name)) : name;

            MyDataTable = new DataTable(name);

            // sensible defaults
            VerticalReadDirectionDown = true;
            HorizontalReadDirectonRtL = true;
        }

        // -----------------------------
        // Identity / metadata
        // -----------------------------
        public string Name { get; set; }
        public string? ID { get; set; }

        public TableType MyTableType { get; set; } = TableType.Other;

        public int CurrentFigureNumber { get; set; }
        public IReadOnlyList<int> FigureNumbers => _figureNumbers;

        // -----------------------------
        // Read directions & header
        // -----------------------------
        public bool VerticalReadDirectionDown { get; set; } = true;
        public bool HorizontalReadDirectonRtL { get; set; } = true;
        public bool HasHeader { get; set; }

        // -----------------------------
        // Dimensions (computed)
        // -----------------------------
        public long NumRows => MyDataTable?.Rows.Count ?? _rows.Count;
        public long NumColumns => MyDataTable?.Columns.Count ?? _columns.Count;

        // -----------------------------
        // Owned objects
        // -----------------------------
        public DataTable MyDataTable { get; }
        public DataRowBuilder? MyRowBuilder { get; private set; }

        public SE_TableRow? CurrentRow { get; private set; }
        public SE_TableColumn? CurrentColumn { get; private set; }

        public IReadOnlyList<SE_TableRow> MyRows => _rows;
        public IReadOnlyList<SE_TableColumn> MyColumns => _columns;

        // -----------------------------
        // Mutators / helpers
        // -----------------------------

        /// <summary>Add a figure number if not already present.</summary>
        public bool AddFigureNumber(int number)
        {
            if (_figureNumbers.Contains(number)) return false;
            _figureNumbers.Add(number);
            return true;
        }

        /// <summary>Adds a column to both the metadata list and the underlying DataTable.</summary>
        public void AddColumn(SE_TableColumn column)
        {
            if (column is null) throw new ArgumentNullException(nameof(column));
            _columns.Add(column);
            CurrentColumn = column;

            // Mirror to DataTable if a name exists
            var name = string.IsNullOrWhiteSpace(column.ColumnName) ? $"Col{_columns.Count}" : column.ColumnName;
            if (!MyDataTable.Columns.Contains(name))
                MyDataTable.Columns.Add(new DataColumn(name, column.DataType ?? typeof(string)));
        }

        /// <summary>
        /// Creates a new row, adds it to the collection, and returns it.
        /// Also prepares a DataRow in the underlying DataTable.
        /// </summary>
        public SE_TableRow CreateRecord()
        {
            var newRow = new SE_TableRow(this);
            _rows.Add(newRow);
            CurrentRow = newRow;

            // Sync with DataTable
            //MyRowBuilder = MyDataTable?.Rows as DataRowBuilder;
            var dr = MyDataTable.NewRow();
            MyDataTable.Rows.Add(dr);

            return newRow;
        }

        /// <summary>Try to set a cell value in the underlying DataTable.</summary>
        public bool TrySetCell(int rowIndex, int columnIndex, object? value)
        {
            if (rowIndex < 0 || columnIndex < 0) return false;
            if (rowIndex >= MyDataTable.Rows.Count || columnIndex >= MyDataTable.Columns.Count) return false;

            MyDataTable.Rows[rowIndex][columnIndex] = value ?? DBNull.Value;
            return true;
        }

        /// <summary>Try to get a cell value from the underlying DataTable.</summary>
        public bool TryGetCell(int rowIndex, int columnIndex, out object? value)
        {
            value = null;
            if (rowIndex < 0 || columnIndex < 0) return false;
            if (rowIndex >= MyDataTable.Rows.Count || columnIndex >= MyDataTable.Columns.Count) return false;

            var v = MyDataTable.Rows[rowIndex][columnIndex];
            value = v is DBNull ? null : v;
            return true;
        }

        /// <summary>Clears rows and DataTable contents but keeps schema and metadata.</summary>
        public void ClearRows()
        {
            _rows.Clear();
            MyDataTable.Rows.Clear();
            CurrentRow = null;
        }

        /// <summary>Clears all columns and schema (be careful!).</summary>
        public void ClearColumns()
        {
            _columns.Clear();
            MyDataTable.Columns.Clear();
            CurrentColumn = null;
        }
    }

    // NOTE:
    // Assumes SE_TableRow and SE_TableColumn exist elsewhere (as in your original code).
    // If you want, we can refactor those to SE_TableRow / SE_TableColumn next for a fully
    // consistent naming scheme.
}
