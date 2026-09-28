using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

/// <summary>PD Quick's systems table. Other SE_System associations are not edited by this form.</summary>
public sealed class SystemsLibraryStore
{
    private static readonly string[] Mapped = { "ID", "Name", "Description", "SystemType" };
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PD Quick", "PDQuick.db");
    public string DatabasePath { get; }

    public SystemsLibraryStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? DefaultPath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false, ForeignKeys = true
        }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS SE_System (
                    ID TEXT NOT NULL PRIMARY KEY,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    SystemType INTEGER NOT NULL CHECK(SystemType IN (0,1,2,3,4))
                );
                CREATE TABLE IF NOT EXISTS ProjectSystem (
                    ProjectId TEXT NOT NULL,
                    SystemId TEXT NOT NULL REFERENCES SE_System(ID),
                    PRIMARY KEY(ProjectId, SystemId)
                );
                """;
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(connection, "SE_System", typeof(SE_System), Mapped);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public IReadOnlyList<SE_System> Load(string? projectId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT ID, Name, Description, SystemType FROM SE_System WHERE ($project IS NULL OR ID IN (SELECT SystemId FROM ProjectSystem WHERE ProjectId=$project)) ORDER BY Name COLLATE NOCASE, ID;";
        command.Parameters.AddWithValue("$project", (object?)projectId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var systems = new List<SE_System>();
        while (reader.Read())
        {
            var type = (SE_System.SystemTypeEnum)reader.GetInt32(3);
            if (!Enum.IsDefined(type)) throw new InvalidDataException("A saved system has an unsupported SystemType.");
            systems.Add(new SE_System
            {
                ID = reader.GetString(0), Name = reader.GetString(1),
                Description = reader.GetString(2), SystemType = type
            });
        }
        reader.Close();
        foreach (var system in systems) ObjectPropertyColumns.Restore(connection, "SE_System", "ID", system.ID!, system, Mapped);
        return systems;
    }

    public void SaveNew(SE_System system, string? projectId = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (string.IsNullOrWhiteSpace(system.Name)) throw new ArgumentException("Enter a system name.");
        if (!Enum.IsDefined(system.SystemType)) throw new ArgumentException("Choose a valid system type.");
        var id = string.IsNullOrWhiteSpace(system.ID) ? Guid.NewGuid().ToString() : system.ID;
        using var connection = Open();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO SE_System (ID, Name, Description, SystemType) VALUES ($id, $name, $description, $type);";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", system.Name.Trim());
        command.Parameters.AddWithValue("$description", system.Description ?? "");
        command.Parameters.AddWithValue("$type", (int)system.SystemType);
        command.ExecuteNonQuery();
        if (projectId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
            using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = "INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$system);";
            link.Parameters.AddWithValue("$project", projectId);
            link.Parameters.AddWithValue("$system", id);
            link.ExecuteNonQuery();
        }
        ObjectPropertyColumns.Save(connection, transaction, "SE_System", "ID", id, system, Mapped);
        transaction.Commit();
        system.ID = id;
        system.Name = system.Name.Trim();
    }
    public void AddToProject(string projectId, string systemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$system) ON CONFLICT(ProjectId,SystemId) DO NOTHING;";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$system", systemId);
        command.ExecuteNonQuery();
    }}
