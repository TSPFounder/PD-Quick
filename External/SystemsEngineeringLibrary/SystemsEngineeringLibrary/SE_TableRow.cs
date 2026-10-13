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
    /// Represents a single row in an SE_Table.
    /// Wraps a DataRow and optional typed cell list.
    /// </summary>
    public class SE_TableRow
    {
        // -----------------------------
        // Backing fields
        // -----------------------------
        private readonly SE_Table _table;
        private readonly DataRow _dataRow;
        private readonly DataRowBuilder? _rowBuilder;
        private readonly List<SE_TableCell> _rowValues = new();

        // -----------------------------
        // Construction
        // -----------------------------
        public SE_TableRow(SE_Table table)
        {
            _table = table ?? throw new ArgumentNullException(nameof(table));

            // Underlying DataTable row
            _dataRow = _table.MyDataTable?.NewRow()
                       ?? throw new InvalidOperationException("SE_Table has no valid DataTable.");

            // Not always used — kept for backward compatibility
            _rowBuilder = _table.MyRowBuilder;

            // Auto-append new row into the DataTable
            _table.MyDataTable.Rows.Add(_dataRow);
        }

        // -----------------------------
        // Properties
        // -----------------------------
        /// <summary>Parent table.</summary>
        public SE_Table Table => _table;

        /// <summary>Underlying DataRow.</summary>
        public DataRow DataRow => _dataRow;

        /// <summary>
        /// Optional stored DataRowBuilder (legacy compatibility).
        /// </summary>
        public DataRowBuilder? RowBuilder => _rowBuilder;

        /// <summary>
        /// User-defined cell objects mapped onto this row.
        /// </summary>
        public IReadOnlyList<SE_TableCell> RowValues => _rowValues;


        // -----------------------------
        // Index helpers
        // -----------------------------

        /// <summary>
        /// Set a cell value by column index.
        /// </summary>
        public bool TrySet(int columnIndex, object? value)
        {
            if (columnIndex < 0 || columnIndex >= _table.MyDataTable.Columns.Count)
                return false;

            _dataRow[columnIndex] = value ?? DBNull.Value;
            return true;
        }

        /// <summary>
        /// Gets a cell value by column index.
        /// </summary>
        public bool TryGet(int columnIndex, out object? value)
        {
            value = null;
            if (columnIndex < 0 || columnIndex >= _table.MyDataTable.Columns.Count)
                return false;

            var v = _dataRow[columnIndex];
            value = v is DBNull ? null : v;
            return true;
        }

        /// <summary>
        /// Sets a named column value.
        /// </summary>
        public bool TrySet(string columnName, object? value)
        {
            if (!_table.MyDataTable.Columns.Contains(columnName))
                return false;

            _dataRow[columnName] = value ?? DBNull.Value;
            return true;
        }

        /// <summary>
        /// Gets a named column value.
        /// </summary>
        public bool TryGet(string columnName, out object? value)
        {
            value = null;

            if (!_table.MyDataTable.Columns.Contains(columnName))
                return false;

            var v = _dataRow[columnName];
            value = v is DBNull ? null : v;
            return true;
        }


        // -----------------------------
        // Value list helpers
        // -----------------------------
        public void AddCell(SE_TableCell cell)
        {
            if (cell is null) throw new ArgumentNullException(nameof(cell));
            _rowValues.Add(cell);
        }

        public bool RemoveCell(SE_TableCell cell)
            => cell is not null && _rowValues.Remove(cell);
    }
}

