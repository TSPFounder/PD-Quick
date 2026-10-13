using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class SystemsLibraryStore
{
    public void RemoveSubsystem(string projectId,SE_System parent,string childId)
    {
        ValidateParent(projectId,parent.ID!);
        ArgumentException.ThrowIfNullOrWhiteSpace(childId);
        SE_System child;
        using(var db=Open())
        {
            using var cmd=db.CreateCommand();cmd.CommandText="SELECT ID,Name,Description,SystemType,COALESCE(WBS_Level,0) FROM SE_System WHERE ID=$id";cmd.Parameters.AddWithValue("$id",childId);
            using(var reader=cmd.ExecuteReader())
            {
                if(!reader.Read())throw new InvalidOperationException("The selected subsystem no longer exists.");
                child=new SE_System { ID=reader.GetString(0),Name=reader.GetString(1),Description=reader.GetString(2),SystemType=(SE_System.SystemTypeEnum)reader.GetInt32(3),WBS_Level=reader.GetInt16(4) };
            }
            ObjectPropertyColumns.Restore(db,"SE_System","ID",childId,child,Mapped.Concat(new[] { nameof(SE_System.Components) }).ToArray());
            RefreshComponentReferences(db,null,child);
        }
        var affected=LoadAffectedParentSystems(parent,null).ToList();affected.Add(child);
        var previous=parent.Subsystems.ToList();var files=new Dictionary<string,string>();
        try
        {
            UpdateCore(projectId,parent,(db,tx)=>
            {
                using var cmd=db.CreateCommand();cmd.Transaction=tx;
                cmd.CommandText="DELETE FROM SystemSubsystem WHERE ParentSystemId=$parent AND ChildSystemId=$child";
                cmd.Parameters.AddWithValue("$parent",parent.ID!);cmd.Parameters.AddWithValue("$child",childId);
                if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("The selected subsystem is no longer attached to this system.");
                foreach(var system in affected)
                {
                    system.ParentSystem=ReadSystemReferences(db,tx,system.ID!,true).FirstOrDefault();
                    foreach(var old in system.Subsystems.ToList())system.RemoveSubsystem(old);
                    foreach(var reference in ReadSystemReferences(db,tx,system.ID!,false))system.AddSubsystem(reference);
                    files[GetJsonPath(system.ID!)]=ObjectPropertyColumns.SerializeObject(system);
                }
            },files);
        }
        catch
        {
            foreach(var item in parent.Subsystems.ToList())parent.RemoveSubsystem(item);
            foreach(var item in previous)parent.AddSubsystem(item);
            throw;
        }
    }
}
