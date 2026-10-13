using System.IO;
using CAD;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class SystemsLibraryStore
{
    private void EnsureAssemblyDesignSchema(SqliteConnection db)
    {
        new DesignsStore(DatabasePath).Initialize();
        new FusionCadObjectStore(DatabasePath).InitializeAssembly();
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
            CREATE TABLE IF NOT EXISTS SystemObjectMembership (
              ProjectId TEXT NOT NULL,SystemId TEXT NOT NULL REFERENCES SE_System(ID) ON DELETE CASCADE,
              PropertyName TEXT NOT NULL,ObjectTable TEXT NOT NULL,ObjectId TEXT NOT NULL,
              PRIMARY KEY(ProjectId,SystemId,PropertyName,ObjectTable,ObjectId));
            """;
        cmd.ExecuteNonQuery();
    }

    private void SaveAssemblyDesign(SqliteConnection db,SqliteTransaction tx,string projectId,SE_System system,Dictionary<string,string> files)
    {
        if(system.MyAssembly is not { } assembly)return;
        assembly.Name=string.IsNullOrWhiteSpace(assembly.Name)?system.Name+" Assembly":assembly.Name.Trim();
        var model=assembly.MyModel??=new CAD_Model();
        if(model.MySystem is { ID: { Length: >0 } owner } && owner!=system.ID)
            throw new InvalidOperationException("The assembly belongs to another system. Remove that association before assigning it here.");
        model.Name=assembly.Name;model.Description=assembly.Description;model.Version=assembly.Version;
        model.ModelType=CAD_Model.CAD_ModelTypeEnum.Assembly;model.CAD_AppName=CAD_Model.CAD_AppEnum.Fusion360;model.FileType=CAD_Model.CAD_FileTypeEnum.f3z;
        model.MySystem=new SE_System { ID=system.ID,Name=system.Name,SystemType=system.SystemType,WBS_Level=system.WBS_Level };
        using var cmd=db.CreateCommand();cmd.Transaction=tx;
        cmd.CommandText="""
            SELECT a.RecordId,COALESCE(a.DesignId,(SELECT DesignId FROM SystemDesign WHERE ProjectId=$p AND SystemId=$s AND CadObjectId=a.RecordId AND DesignType='CAD_Assembly' LIMIT 1)),a.JsonPath,a.FusionProjectId FROM CAD_Assembly a
            WHERE a.ProjectId=$p AND (a.RecordId IN (
              SELECT ObjectId FROM SystemObjectMembership WHERE ProjectId=$p AND SystemId=$s AND PropertyName='MyAssembly' AND ObjectTable='CAD_Assembly')
              OR a.RecordId IN (SELECT CadObjectId FROM SystemDesign WHERE ProjectId=$p AND SystemId=$s AND DesignType='CAD_Assembly'))
            ORDER BY CASE WHEN a.RecordId IN (SELECT ObjectId FROM SystemObjectMembership WHERE ProjectId=$p AND SystemId=$s AND PropertyName='MyAssembly') THEN 0 ELSE 1 END LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$p",projectId);cmd.Parameters.AddWithValue("$s",system.ID!);
        string objectId=Guid.NewGuid().ToString(),designId=Guid.NewGuid().ToString(),fusionId="";
        string? path=null;
        using(var reader=cmd.ExecuteReader())if(reader.Read())
        {
            objectId=reader.GetString(0);if(!reader.IsDBNull(1)&&!string.IsNullOrWhiteSpace(reader.GetString(1)))designId=reader.GetString(1);
            path=reader.GetString(2);fusionId=reader.GetString(3);
        }
        path??=Path.Combine(Path.GetDirectoryName(DatabasePath)!,"FusionObjects","CAD_Assembly",objectId+".json");
        var json=ObjectPropertyColumns.SerializeObject(assembly);
        cmd.Parameters.Clear();cmd.CommandText="""
            INSERT INTO Designs(Id,ProjectId,Name,Description,Version,FilePath,ModelType,CADApp,FileType)
              VALUES($d,$p,$n,$description,$version,$file,$type,$app,$format)
              ON CONFLICT(Id) DO UPDATE SET Name=excluded.Name,Description=excluded.Description,Version=excluded.Version,FilePath=excluded.FilePath,ModelType=excluded.ModelType,CADApp=excluded.CADApp,FileType=excluded.FileType;
            INSERT INTO CAD_Assembly(RecordId,ProjectId,FusionProjectId,DesignId,DesignKind,DisplayName,JsonPath,DataJson)
              VALUES($id,$p,$fusion,$d,'Assembly',$n,$path,$json)
              ON CONFLICT(RecordId) DO UPDATE SET DesignId=excluded.DesignId,DisplayName=excluded.DisplayName,DataJson=excluded.DataJson;
            DELETE FROM SystemObjectMembership WHERE ProjectId=$p AND SystemId=$s AND PropertyName='MyAssembly';
            INSERT INTO SystemObjectMembership VALUES($p,$s,'MyAssembly','CAD_Assembly',$id);
            INSERT INTO SystemDesign(ProjectId,SystemId,DesignId,DesignType,CadObjectId) VALUES($p,$s,$d,'CAD_Assembly',$id)
              ON CONFLICT(ProjectId,DesignId) DO UPDATE SET SystemId=excluded.SystemId,DesignType=excluded.DesignType,CadObjectId=excluded.CadObjectId;
            """;
        foreach(var pair in new (string,object?)[] { ("$d",designId),("$p",projectId),("$n",model.Name),("$description",model.Description),("$version",model.Version),("$file",model.FilePath),("$type",(int)model.ModelType),("$app",(int)model.CAD_AppName),("$format",(int)model.FileType),("$id",objectId),("$fusion",fusionId),("$path",path),("$json",json),("$s",system.ID) })cmd.Parameters.AddWithValue(pair.Item1,pair.Item2??DBNull.Value);
        cmd.ExecuteNonQuery();
        ObjectPropertyColumns.Save(db,tx,"CAD_Assembly","RecordId",objectId,assembly);
        ObjectPropertyColumns.Save(db,tx,"Designs","Id",designId,model,"Name","Description","Version","FilePath","ModelType","CAD_AppName","FileType");
        files[path]=json;
        files[Path.Combine(Path.GetDirectoryName(DatabasePath)!,"Designs",designId+".json")]=ObjectPropertyColumns.SerializeObject(model);
    }
}
