using Microsoft.Data.Sqlite;
using PDQStudio.Services;

public sealed class SysMlObjectSchemaTests
{
    [Fact] public void Every_concrete_block_and_diagram_property_is_covered_without_ancestor_tables()
    {
        var dir=Path.Combine(Path.GetTempPath(),"sysml-schema-"+Guid.NewGuid());Directory.CreateDirectory(dir);
        try
        {
            var store=new SysMlObjectSchema(Path.Combine(dir,"app.db"));store.Initialize();store.Initialize();
            using var db=new SqliteConnection("Data Source="+store.DatabasePath+";Pooling=False");db.Open();using var cmd=db.CreateCommand();
            foreach(var (table,types) in new[]{("SysML_Blocks",SysMlObjectSchema.BlockTypes),("SysML_Diagrams",SysMlObjectSchema.DiagramTypes)})
            {
                cmd.CommandText=$"PRAGMA table_info({table})";var columns=new Dictionary<string,string>();
                using(var r=cmd.ExecuteReader())while(r.Read())columns.Add(r.GetString(1),r.GetString(2));
                foreach(var p in types.SelectMany(SysMlObjectSchema.Properties))Assert.Contains(SysMlObjectSchema.ColumnName(p),columns.Keys);
                Assert.DoesNotContain("ReadOnlyMetadataJson",columns.Keys);
                cmd.CommandText=$"INSERT INTO {table}(ProjectId,Id,ObjectType) VALUES('a','same','Test'),('b','same','Test')";cmd.ExecuteNonQuery();
                cmd.CommandText=$"INSERT INTO {table}(ProjectId,Id,ObjectType) VALUES('a','same','Test')";Assert.Throws<SqliteException>(()=>cmd.ExecuteNonQuery());
            }
            cmd.CommandText="SELECT count(*) FROM sqlite_master WHERE type='table'";Assert.Equal(2L,cmd.ExecuteScalar());
            cmd.CommandText="PRAGMA table_info(SysML_Blocks)";
            var blockColumns=new Dictionary<string,string>();using(var r=cmd.ExecuteReader())while(r.Read())blockColumns.Add(r.GetString(1),r.GetString(2));
            Assert.Equal("REAL",blockColumns["MassKg"]);Assert.Equal("TEXT",blockColumns["CreatedOn"]);
        }
        finally {Directory.Delete(dir,true);}
    }
    [Fact] public void Existing_application_data_is_preserved()
    {
        var dir=Path.Combine(Path.GetTempPath(),"sysml-preserve-"+Guid.NewGuid());Directory.CreateDirectory(dir);
        try
        {
            var path=Path.Combine(dir,"app.db");
            using(var db=new SqliteConnection("Data Source="+path+";Pooling=False"))
            {db.Open();using var cmd=db.CreateCommand();cmd.CommandText="CREATE TABLE SysMl(Id TEXT);INSERT INTO SysMl VALUES('existing');";cmd.ExecuteNonQuery();}
            new SysMlObjectSchema(path).Initialize();
            using(var db=new SqliteConnection("Data Source="+path+";Pooling=False"))
            {db.Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT Id FROM SysMl";Assert.Equal("existing",cmd.ExecuteScalar());}
        }
        finally{Directory.Delete(dir,true);}
    }
}
