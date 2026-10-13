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
    /// Column definition for an SE_Table. Wraps a DataColumn and carries metadata.
    /// </summary>
    public sealed class SE_TableColumn :DataColumn
    {
        // -----------------------------
        // Types
        // -----------------------------
        public enum ColumnTypeEnum
        {
            String = 0,
            Integer,
            Boolean,
            Double,
            Single,
            DateTime,
            Object,
            Other
        }

        // -----------------------------
        // State
        // -----------------------------
        private readonly List<SE_TableCell> _values = new();

        // -----------------------------
        // Construction
        // -----------------------------
        public SE_TableColumn()
            : this(name: null, type: ColumnTypeEnum.String, id: null, description: null) { }

        public SE_TableColumn(string? name,
                              ColumnTypeEnum type = ColumnTypeEnum.String,
                              string? id = null,
                              string? description = null)
        {
            ColumnName = string.IsNullOrWhiteSpace(name) ? string.Empty : name;
            ID = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id;
            Description = description;

            ColumnType = type;
            SystemType = MapToSystemType(type);
            DataColumn = new DataColumn(ColumnName, SystemType);
        }

        // -----------------------------
        // Identification / metadata
        // -----------------------------
        public string? ColumnName { get; set; }
        public string? ID { get; set; }
        public string? Description { get; set; }

        // -----------------------------
        // Typing
        // -----------------------------
        public ColumnTypeEnum ColumnType { get; private set; }

        /// <summary>.NET system type used by the underlying DataColumn.</summary>
        public Type SystemType { get; private set; } = typeof(string);

        /// <summary>Backed DataColumn instance for this table column.</summary>
        public DataColumn DataColumn { get; private set; }

        // -----------------------------
        // Ownership
        // -----------------------------
        /// <summary>Owning table (set when bound to a table).</summary>
        public SE_Table? Table { get; internal set; }

        /// <summary>Optional cell objects associated with this column.</summary>
        public IReadOnlyList<SE_TableCell> ColumnValues => _values;

        // -----------------------------
        // Binding helpers
        // -----------------------------
        /// <summary>
        /// Ensure this column exists in the target table's DataTable. If a column
        /// with the same name exists, either re-use it or overwrite it.
        /// </summary>
        public void EnsureInDataTable(SE_Table table, bool overwriteIfExists = false)
        {
            if (table is null) throw new ArgumentNullException(nameof(table));
            if (string.IsNullOrWhiteSpace(ColumnName))
                throw new InvalidOperationException("Column Name must be specified before binding to a table.");

            var dt = table.MyDataTable ?? throw new InvalidOperationException("SE_Table has no DataTable.");

            if (dt.Columns.Contains(ColumnName))
            {
                if (overwriteIfExists)
                {
                    dt.Columns.Remove(ColumnName);
                }
                else
                {
                    // Reuse existing; update our reference and sync typing metadata
                    DataColumn = dt.Columns[ColumnName]!;
                    SystemType = DataColumn.DataType;
                    Table = table;
                    return;
                }
            }

            // Fresh add
            DataColumn = new DataColumn(ColumnName, SystemType);
            dt.Columns.Add(DataColumn);
            Table = table;
        }

        /// <summary>
        /// Change the column's .NET system type and update the underlying DataColumn.
        /// </summary>
        public void SetSystemType(Type systemType)
        {
            SystemType = systemType ?? throw new ArgumentNullException(nameof(systemType));
            DataColumn.DataType = SystemType;
            ColumnType = MapFromSystemType(SystemType);
        }

        /// <summary>
        /// Convenience: set system type from a type name (e.g. "System.Int32").
        /// </summary>
        public Type SetMySystemType(string systemTypeName)
        {
            if (string.IsNullOrWhiteSpace(systemTypeName))
                throw new ArgumentException("System type name is required.", nameof(systemTypeName));

            var t = Type.GetType(systemTypeName, throwOnError: false, ignoreCase: true)
                    ?? throw new ArgumentException($"Unknown system type '{systemTypeName}'.", nameof(systemTypeName));

            SetSystemType(t);
            return SystemType;
        }

        /// <summary>Allow or disallow nulls in this column.</summary>
        public void SetAllowNulls(bool allowNulls = true) => DataColumn.AllowDBNull = allowNulls;

        /// <summary>Set a default value for new rows (null maps to DBNull).</summary>
        public void SetDefaultValue(object? value) => DataColumn.DefaultValue = value ?? DBNull.Value;

        // -----------------------------
        // Value list helpers
        // -----------------------------
        public void AddCell(SE_TableCell cell)
        {
            if (cell is null) throw new ArgumentNullException(nameof(cell));
            _values.Add(cell);
        }

        public bool RemoveCell(SE_TableCell cell) => cell is not null && _values.Remove(cell);

        // -----------------------------
        // Mapping helpers
        // -----------------------------
        private static Type MapToSystemType(ColumnTypeEnum t) => t switch
        {
            ColumnTypeEnum.String => typeof(string),
            ColumnTypeEnum.Integer => typeof(int),
            ColumnTypeEnum.Boolean => typeof(bool),
            ColumnTypeEnum.Double => typeof(double),
            ColumnTypeEnum.Single => typeof(float),
            ColumnTypeEnum.DateTime => typeof(DateTime),
            ColumnTypeEnum.Object => typeof(object),
            _ => typeof(object)
        };

        private static ColumnTypeEnum MapFromSystemType(Type t)
        {
            if (t == typeof(string)) return ColumnTypeEnum.String;
            if (t == typeof(int)) return ColumnTypeEnum.Integer;
            if (t == typeof(bool)) return ColumnTypeEnum.Boolean;
            if (t == typeof(double)) return ColumnTypeEnum.Double;
            if (t == typeof(float)) return ColumnTypeEnum.Single;
            if (t == typeof(DateTime)) return ColumnTypeEnum.DateTime;
            if (t == typeof(object)) return ColumnTypeEnum.Object;
            return ColumnTypeEnum.Other;
        }
    }
}
