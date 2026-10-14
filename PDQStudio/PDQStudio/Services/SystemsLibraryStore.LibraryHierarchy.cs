using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using SE_Library;

namespace PDQStudio.Services;

public sealed partial class SystemsLibraryStore
{
    private static string LibraryTable(SystemLibraryType item) => "Library_" +
        new string((item.Library + "_" + item.Name).Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray()) + "_" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(item.Type.FullName!)))[..8];

    /// <summary>Creates the whole draft in one transaction; failed JSON writes roll back every row and relationship.</summary>
    public string SaveLibraryHierarchy(string projectId, SystemLibraryNode root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        SystemLibraryNode.Validate(root);
        var nodes = new List<(SystemLibraryNode Node, SystemLibraryNode? Parent, int Level)>();
        void Flatten(SystemLibraryNode node, SystemLibraryNode? parent, int level)
        {
            nodes.Add((node,parent,level));
            foreach (var child in node.Children) Flatten(child,node,level + 1);
        }
        Flatten(root,null,1);
        foreach(var (node,_,level) in nodes)
        {
            node.System.WBS_Level=(short)level;
            node.System.LibraryObjects.Clear();
        }
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS SystemLibraryObjects (
                ID TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, SystemId TEXT NOT NULL REFERENCES SE_System(ID),
                ParentSystemId TEXT REFERENCES SE_System(ID), Library TEXT NOT NULL, TypeName TEXT NOT NULL,
                ObjectTable TEXT NOT NULL, JsonPath TEXT NOT NULL, DataJson TEXT NOT NULL);
            """;
        cmd.ExecuteNonQuery();
        foreach(var type in nodes.Select(n=>n.Node.System.GetType()).Distinct())
            ObjectPropertyColumns.Ensure(db,"SE_System",type,Mapped);
        foreach (var (node,_,_) in nodes.Where(n => n.Node.ObjectType is not null))
        {
            var item = node.ObjectType!; var table = LibraryTable(item);
            cmd.CommandText = $"CREATE TABLE IF NOT EXISTS [{table}] (LibraryObjectId TEXT PRIMARY KEY REFERENCES SystemLibraryObjects(ID))";
            cmd.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(db,table,item.Type,"LibraryObjectId");
            if (node.Model is SE_Component && ComponentTypes.Values.Contains(item.Type) && item.Type!=typeof(SE_Component))
            {
                cmd.CommandText = $"CREATE TABLE IF NOT EXISTS [{item.Name}] (ComponentId TEXT PRIMARY KEY REFERENCES SE_Component(ID),JsonPath TEXT NOT NULL)";
                cmd.ExecuteNonQuery();
                cmd.CommandText = $"PRAGMA table_info([{item.Name}])";
                var cols = new HashSet<string>(); using(var reader=cmd.ExecuteReader()) while(reader.Read()) cols.Add(reader.GetString(1));
                ObjectPropertyColumns.Ensure(db,item.Name,item.Type,cols.Contains("TemplateItemId")
                    ? ["TemplateItemId","StabilizerId","ListName","JsonPath"] : ["ComponentId","JsonPath"]);
            }
        }
        ObjectPropertyColumns.Ensure(db,"SE_Component",typeof(SE_Component),"ID","Name","Version","Description","OwnerSystemId","ObjectTable","ObjectKey","JsonPath","DataJson");
        using var tx = db.BeginTransaction(); cmd.Transaction = tx;
        var files = new Dictionary<string,string>();
        foreach (var (node,parent,level) in nodes)
        {
            var system=node.System; system.Name=system.Name!.Trim(); system.WBS_Level=(short)level;
            system.ParentSystem=parent is null ? null : Reference(parent.System);
            foreach(var child in system.Subsystems.ToList())system.RemoveSubsystem(child);
            foreach(var child in node.Children)system.AddSubsystem(Reference(child.System));
            cmd.CommandText="INSERT INTO SE_System(ID,Name,Description,SystemType) VALUES($id,$name,$desc,$type); INSERT INTO ProjectSystem(ProjectId,SystemId) VALUES($project,$id);";
            cmd.Parameters.Clear();cmd.Parameters.AddWithValue("$id",system.ID!);cmd.Parameters.AddWithValue("$name",system.Name);cmd.Parameters.AddWithValue("$desc",system.Description??"");cmd.Parameters.AddWithValue("$type",(int)system.SystemType);cmd.Parameters.AddWithValue("$project",projectId);cmd.ExecuteNonQuery();
        }
        foreach (var (node,parent,_) in nodes)
        {
            if(parent is not null)
            {
                cmd.CommandText="INSERT INTO SystemSubsystem(ParentSystemId,ChildSystemId) VALUES($p,$c)";cmd.Parameters.Clear();cmd.Parameters.AddWithValue("$p",parent.System.ID!);cmd.Parameters.AddWithValue("$c",node.System.ID!);cmd.ExecuteNonQuery();
            }
            if(node.ObjectType is not { } item)continue;
            var model=node.Model!; var id=node.System.ID!; var table=LibraryTable(item);
            var owner = model is SE_Component && parent is not null ? parent.System : node.System;
            foreach(var identity in new[]{"ID","Id"})
            {
                var property=item.Type.GetProperty(identity);
                if(property?.PropertyType==typeof(string)&&property.SetMethod?.IsPublic==true)property.SetValue(model,id);
            }
            var name=item.Type.GetProperty("Name"); if(name?.PropertyType==typeof(string)&&name.SetMethod?.IsPublic==true)name.SetValue(model,node.System.Name);
            var back=item.Type.GetProperty("MySystem"); if(back?.PropertyType==typeof(SE_System)&&back.SetMethod?.IsPublic==true)back.SetValue(model,Reference(owner));
            var path=Path.Combine(Path.GetDirectoryName(DatabasePath)!,"SystemLibraryObjects",item.Library,id+".json");
            var reference=new SystemLibraryObject {ID=id,Name=node.System.Name!,Library=item.Library,TypeName=item.Type.FullName!,ObjectTable=table,JsonPath=path};
            owner.LibraryObjects.Add(reference);
            if(owner!=node.System)node.System.LibraryObjects.Add(reference);
            // Structural library objects also participate in the existing Components editor and ownership tables.
            if(model is SE_Component component && ComponentTypes.Values.Contains(item.Type))
            {
                component.MySystem=Reference(owner);
                var json=ObjectPropertyColumns.SerializeObject(component);
                cmd.CommandText="INSERT INTO SE_Component(ID,Name,Version,Description,OwnerSystemId,ObjectTable,ObjectKey,JsonPath,DataJson) VALUES($id,$name,$v,$d,$owner,$table,$id,$path,$json); INSERT INTO ProjectComponent(ProjectId,ComponentId) VALUES($project,$id);";
                cmd.Parameters.Clear();foreach(var v in new (string,object?)[]{("$id",id),("$name",component.Name),("$v",component.Version),("$d",component.Description),("$owner",owner.ID),("$table",item.Name),("$path",path),("$json",json),("$project",projectId)})cmd.Parameters.AddWithValue(v.Item1,v.Item2??DBNull.Value);cmd.ExecuteNonQuery();
                var componentReference=new SE_Component{ID=id,Name=component.Name,Version=component.Version,Description=component.Description,MySystem=component.MySystem,MyCAD_Model=component.MyCAD_Model};
                componentReference.Parameters.AddRange(component.Parameters);componentReference.Interfaces.AddRange(component.Interfaces);componentReference.Tests.AddRange(component.Tests);componentReference.Requirements.AddRange(component.Requirements);
                ObjectPropertyColumns.Save(db,tx,"SE_Component","ID",id,componentReference,"ID","Name","Version","Description","OwnerSystemId","ObjectTable","ObjectKey","JsonPath","DataJson");
                if(item.Type!=typeof(SE_Component))
                {
                cmd.CommandText=$"PRAGMA table_info([{item.Name}])";var cols=new HashSet<string>();using(var reader=cmd.ExecuteReader())while(reader.Read())cols.Add(reader.GetString(1));
                var template=cols.Contains("TemplateItemId");var key=template?"TemplateItemId":"ComponentId";
                cmd.CommandText=template?$"INSERT INTO [{item.Name}](TemplateItemId,StabilizerId,ListName,JsonPath) VALUES($id,$owner,'Components',$path)":$"INSERT INTO [{item.Name}](ComponentId,JsonPath) VALUES($id,$path)";cmd.ExecuteNonQuery();
                ObjectPropertyColumns.Save(db,tx,item.Name,key,id,component,template?["TemplateItemId","StabilizerId","ListName","JsonPath"]:["ComponentId","JsonPath"]);
                }
            }
        }
        // References must be complete before any aggregate is serialized.
        foreach(var (node,_,_) in nodes)
        {
            RefreshComponentReferences(db,tx,node.System);
            ObjectPropertyColumns.Save(db,tx,"SE_System","ID",node.System.ID!,node.System,Mapped);
            files[GetJsonPath(node.System.ID!)]=ObjectPropertyColumns.SerializeObject(node.System);
            if(node.ObjectType is not { } item)continue;
            var table=LibraryTable(item);var id=node.System.ID!;
            var reference=node.System.LibraryObjects.Single(x=>x.ID==id);
            var json=ObjectPropertyColumns.SerializeObject(node.Model!);files[reference.JsonPath]=json;
            cmd.CommandText="INSERT INTO SystemLibraryObjects(ID,ProjectId,SystemId,ParentSystemId,Library,TypeName,ObjectTable,JsonPath,DataJson) VALUES($id,$p,$id,$parent,$lib,$type,$table,$path,$json)";
            cmd.Parameters.Clear();foreach(var v in new (string,object?)[]{("$id",id),("$p",projectId),("$parent",node.System.ParentSystem?.ID),("$lib",item.Library),("$type",item.Type.FullName),("$table",table),("$path",reference.JsonPath),("$json",json)})cmd.Parameters.AddWithValue(v.Item1,v.Item2??DBNull.Value);cmd.ExecuteNonQuery();
            cmd.CommandText=$"INSERT INTO [{table}](LibraryObjectId) VALUES($id)";cmd.ExecuteNonQuery();
            ObjectPropertyColumns.Save(db,tx,table,"LibraryObjectId",id,node.Model!,"LibraryObjectId");
        }
        var written=new List<string>();
        try
        {
            foreach(var file in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.Key)!);
                // Every hierarchy has fresh IDs; never overwrite another object's export.
                using var stream=new FileStream(file.Key,FileMode.CreateNew,FileAccess.Write);
                written.Add(file.Key);using var writer=new StreamWriter(stream);writer.Write(file.Value);
            }
            tx.Commit();
        }
        catch { foreach(var path in written.AsEnumerable().Reverse())File.Delete(path); throw; }
        return root.System.ID!;
    }

    private static SE_System Reference(SE_System s)=>new(){ID=s.ID,Name=s.Name,Description=s.Description,SystemType=s.SystemType,WBS_Level=s.WBS_Level,MyUsers=[]};
}
