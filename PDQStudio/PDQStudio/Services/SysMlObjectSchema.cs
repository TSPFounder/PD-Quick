extern alias SysMlObjects;
using System.IO;
using System.Reflection;
using Microsoft.Data.Sqlite;
using LibraryObjects = SysMlObjects::SysML;

namespace PDQStudio.Services;

/// <summary>One project-scoped row per block/diagram, not one row per ancestor class.</summary>
public sealed class SysMlObjectSchema
{
    public string DatabasePath { get; }
    public SysMlObjectSchema(string? databasePath=null) => DatabasePath=databasePath??SystemsLibraryStore.DefaultPath;
    public static IReadOnlyList<Type> BlockTypes => Types(typeof(LibraryObjects.SysML_Block));
    public static IReadOnlyList<Type> DiagramTypes => Types(typeof(LibraryObjects.SysML_Diagram));
    static Type[] Types(Type root) => root.Assembly.GetTypes().Where(t=>!t.IsAbstract && root.IsAssignableFrom(t)).OrderBy(t=>t.Name).ToArray();
    public static PropertyInfo[] Properties(Type type) => type.GetProperties(BindingFlags.Public|BindingFlags.Instance)
        .Where(p=>p.CanRead && p.GetIndexParameters().Length==0 && p.Name!="ReadOnlyMetadata").ToArray();
    static Type ValueType(Type t)=>Nullable.GetUnderlyingType(t)??t;
    static bool Scalar(Type t)
    {
        t=ValueType(t);
        return t.IsEnum||t.IsPrimitive||t==typeof(decimal)||t==typeof(string)||t==typeof(Guid)||
            t==typeof(DateTime)||t==typeof(DateTimeOffset)||t==typeof(Uri);
    }
    public static string ColumnName(PropertyInfo property)=>property.Name+(Scalar(property.PropertyType)?"":"Json");
    static string SqlType(Type type)
    {
        type=ValueType(type);
        return type.IsEnum||type==typeof(bool)||type==typeof(byte)||type==typeof(short)||type==typeof(int)||type==typeof(long)?"INTEGER":
            type==typeof(float)||type==typeof(double)||type==typeof(decimal)?"REAL":"TEXT";
    }
    static string Quote(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(DatabasePath))!);
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=DatabasePath,Pooling=false}.ToString());db.Open();
        using var tx=db.BeginTransaction();
        foreach(var (table,types) in new[]{("SysML_Blocks",BlockTypes),("SysML_Diagrams",DiagramTypes)})
        {
            using var cmd=db.CreateCommand();cmd.Transaction=tx;
            // References are optional links to existing file/creation records, not copies of those records.
            cmd.CommandText=$"""
                CREATE TABLE IF NOT EXISTS {Quote(table)} (
                    ProjectId TEXT NOT NULL CHECK(length(trim(ProjectId))>0),
                    Id TEXT NOT NULL CHECK(length(trim(Id))>0),
                    ObjectType TEXT NOT NULL CHECK(length(trim(ObjectType))>0),
                    SysMlProjectId TEXT, OOSEMCreatedDiagramId TEXT,
                    PRIMARY KEY(ProjectId,Id)
                );
                CREATE INDEX IF NOT EXISTS {Quote("IX_"+table+"_Type")} ON {Quote(table)}(ProjectId,ObjectType);
                """;
            cmd.ExecuteNonQuery();
            var columns=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            cmd.CommandText=$"PRAGMA table_info({Quote(table)})";
            using(var reader=cmd.ExecuteReader())while(reader.Read())columns.Add(reader.GetString(1),reader.GetString(2));
            foreach(var property in types.SelectMany(Properties))
            {
                string name=ColumnName(property),sqlType=SqlType(property.PropertyType);
                if(columns.TryGetValue(name,out var existing))
                {
                    if(existing!=sqlType)throw new InvalidOperationException($"Conflicting SQL types for {table}.{name}: {existing} and {sqlType}.");
                    continue;
                }
                cmd.CommandText=$"ALTER TABLE {Quote(table)} ADD COLUMN {Quote(name)} {sqlType}";cmd.ExecuteNonQuery();columns.Add(name,sqlType);
            }
        }
        tx.Commit();
    }
}
