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
    /// A single cell in an SE_Table, with lightweight metadata, typing, and an optional value.
    /// </summary>
    public sealed class SE_TableCell
    {
        // -----------------------------
        // Types
        // -----------------------------
        public enum CellDataType
        {
            Double = 0,
            Single,
            Int32,
            Int16,
            Int64,
            Boolean,
            String,
            DateTime,
            Object,
            Other
        }

        // -----------------------------
        // Construction
        // -----------------------------
        public SE_TableCell(CellDataType dataType)
        {
            DataType = dataType;
        }

        public SE_TableCell(string? id,
                            string? name,
                            CellDataType dataType,
                            object? value = null,
                            string? rowId = null,
                            string? columnId = null,
                            string? description = null)
            : this(dataType)
        {
            ID = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id!;
            Name = name;
            Description = description;
            RowID = rowId;
            ColumnID = columnId;
            Value = value;
        }

        // -----------------------------
        // Identification / metadata
        // -----------------------------
        public string? ID { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }

        /// <summary>Row identifier this cell belongs to, if tracked.</summary>
        public string? RowID { get; set; }

        /// <summary>Column identifier this cell belongs to, if tracked.</summary>
        public string? ColumnID { get; set; }

        // -----------------------------
        // Typing & value
        // -----------------------------
        public CellDataType DataType { get; private set; }

        /// <summary>
        /// Optional value stored in the cell. Consumers should respect <see cref="DataType"/>.
        /// </summary>
        public object? Value { get; set; }

        /// <summary>
        /// Convenience: best-effort cast of <see cref="Value"/> to <typeparamref name="T"/>.
        /// Returns false if null or incompatible.
        /// </summary>
        public bool TryGet<T>(out T? result)
        {
            if (Value is null)
            {
                result = default;
                return false;
            }

            if (Value is T t)
            {
                result = t;
                return true;
            }

            try
            {
                // Allow numeric/string conversions where reasonable.
                var converted = Convert.ChangeType(Value, typeof(T));
                result = (T?)converted;
                return converted is not null;
            }
            catch
            {
                result = default;
                return false;
            }
        }

        /// <summary>
        /// Optional: records a friendly CLR type name for diagnostics/serialization.
        /// If not explicitly set, falls back to Value?.GetType().FullName.
        /// </summary>
        public string? ObjectTypeName
        {
            get => _objectTypeName ?? Value?.GetType().FullName;
            set => _objectTypeName = value;
        }
        private string? _objectTypeName;

        // -----------------------------
        // Ownership (optional)
        // -----------------------------
        /// <summary>Owning table, if attached during higher-level binding.</summary>
        public SE_Table? Table { get; internal set; }

        /// <summary>Owning column, if tracked by the caller.</summary>
        public SE_TableColumn? Column { get; internal set; }

        // -----------------------------
        // Helpers
        // -----------------------------
        public static CellDataType InferDataTypeFromValue(object? value) => value switch
        {
            null => CellDataType.Other,
            double => CellDataType.Double,
            float => CellDataType.Single,
            int => CellDataType.Int32,
            short => CellDataType.Int16,
            long => CellDataType.Int64,
            bool => CellDataType.Boolean,
            string => CellDataType.String,
            DateTime => CellDataType.DateTime,
            _ => CellDataType.Object
        };

        public void UpdateTypeFromValue()
        {
            DataType = InferDataTypeFromValue(Value);
            ObjectTypeName = Value?.GetType().FullName;
        }
    }
}

