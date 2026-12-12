using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

internal static class SqliteTableJsonExporter
{
    private const string TableQuery = """
        SELECT name FROM pragma_table_list
        WHERE "schema" = 'main' AND type IN ('table', 'virtual') AND name NOT GLOB 'sqlite_*'
        """;

    public static IReadOnlyList<string> ListTables(string databasePath)
    {
        using var connection = OpenReadOnly(databasePath);
        using var command = connection.CreateCommand();
        command.CommandText = TableQuery + " ORDER BY name COLLATE NOCASE, name;";
        using var reader = command.ExecuteReader();
        var tables = new List<string>();
        while (reader.Read())
            tables.Add(reader.GetString(0));
        return tables;
    }

    public static long Export(string databasePath, string table, string outputPath)
    {
        var destination = Path.GetFullPath(outputPath);
        if (!Path.GetExtension(destination).Equals(".json", StringComparison.OrdinalIgnoreCase)
            || destination.Equals(Path.GetFullPath(databasePath), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a separate .json file for the export.", nameof(outputPath));

        using var connection = OpenReadOnly(databasePath);
        using var transaction = connection.BeginTransaction(deferred: true);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = TableQuery + " AND name = $name;";
        command.Parameters.AddWithValue("$name", table);
        if (command.ExecuteScalar() is not string tableName)
            throw new InvalidOperationException("The selected table is no longer available.");

        var identifier = "\"" + tableName.Replace("\"", "\"\"") + "\"";
        command.Parameters.Clear();
        command.CommandText = $"SELECT * FROM main.{identifier};";
        using var reader = command.ExecuteReader();
        var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, $"{Guid.NewGuid():N}.tmp");
        long count = 0;
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            using (var json = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true }))
            {
                json.WriteStartArray();
                while (reader.Read())
                {
                    json.WriteStartObject();
                    for (var i = 0; i < columns.Length; i++)
                    {
                        json.WritePropertyName(columns[i]);
                        switch (reader.GetValue(i))
                        {
                            case DBNull: json.WriteNullValue(); break;
                            case long integer: json.WriteNumberValue(integer); break;
                            case double number when double.IsFinite(number): json.WriteNumberValue(number); break;
                            case double number: json.WriteStringValue(number.ToString(System.Globalization.CultureInfo.InvariantCulture)); break;
                            case byte[] blob: json.WriteBase64StringValue(blob); break;
                            case string value: json.WriteStringValue(value); break;
                            default: throw new InvalidDataException($"Unsupported SQLite value in column {columns[i]}.");
                        }
                    }
                    json.WriteEndObject();
                    count++;
                    if (json.BytesPending >= 64 * 1024)
                        json.Flush();
                }
                json.WriteEndArray();
            }
            File.Move(temporary, destination, overwrite: true);
            return count;
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static SqliteConnection OpenReadOnly(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
