using CAD;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json.Linq;
using System.IO;

namespace PDQStudio.Services;

public sealed partial class FusionCadObjectStore
{
    private object Hydrate(SqliteConnection db,string projectId,string id,string json,Type type)
    {
        var model=ObjectPropertyColumns.DeserializeObject(json,type);
        if(model is not CAD_Assembly assembly)return model;
        assembly.AssemblyId=id;
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT RecordId,DataJson FROM CAD_Assembly WHERE ProjectId=$p AND RecordId<>$id AND
            (json_extract(DataJson,'$.MyParentAssembly.AssemblyId')=$id OR
             (json_extract(DataJson,'$.MyParentAssembly.AssemblyId') IS NULL AND json_extract(DataJson,'$.MyParentAssembly.Name')=$name
              AND (SELECT COUNT(*) FROM CAD_Assembly WHERE ProjectId=$p AND DisplayName=$name)=1))
            ORDER BY DisplayName COLLATE NOCASE;
            """;
        cmd.Parameters.AddWithValue("$p",projectId);cmd.Parameters.AddWithValue("$id",id);cmd.Parameters.AddWithValue("$name",assembly.Name??"");
        using var reader=cmd.ExecuteReader();
        while(reader.Read())
        {
            var childId=reader.GetString(0);var data=JObject.Parse(reader.GetString(1));
            var existing=assembly.MySubassemblies.FirstOrDefault(x=>x.AssemblyId==childId || (x.AssemblyId is null&&x.Name==(string?)data["Name"]));
            if(existing is not null){existing.AssemblyId=childId;continue;}
            assembly.MySubassemblies.Add(new CAD_Assembly {AssemblyId=childId,Name=(string?)data["Name"],Version=(string?)data["Version"],Description=(string?)data["Description"],ConfigurationItemId=(string?)data["ConfigurationItemId"],IsConfigurationItem=(bool?)data["IsConfigurationItem"]??false,IsSubAssembly=true});
        }
        return assembly;
    }

    private Dictionary<string,string> SynchronizeAssemblies(SqliteConnection db,SqliteTransaction tx,string projectId,string id,CAD_Assembly model)
    {
        using var cmd=db.CreateCommand();cmd.Transaction=tx;cmd.CommandText="SELECT RecordId,DisplayName,DataJson,JsonPath FROM CAD_Assembly WHERE ProjectId=$p";cmd.Parameters.AddWithValue("$p",projectId);
        var records=new Dictionary<string,(string Name,string Json,string Path)>();
        using(var reader=cmd.ExecuteReader())while(reader.Read())records.Add(reader.GetString(0),(reader.GetString(1),reader.GetString(2),reader.GetString(3)));
        string? Resolve(CAD_Assembly? reference,bool strict=true)
        {
            if(reference is null)return null;
            if(!string.IsNullOrWhiteSpace(reference.AssemblyId))
            {
                if(reference.AssemblyId!=id&&!records.ContainsKey(reference.AssemblyId))
                {if(strict)throw new InvalidOperationException("The referenced assembly is not in this project.");return null;}
                return reference.AssemblyId;
            }
            var matches=records.Where(x=>x.Value.Name==reference.Name).Select(x=>x.Key).ToList();
            if(matches.Count>1){if(strict)throw new InvalidOperationException("More than one assembly has this name. Select the existing assembly again to identify it.");return null;}
            return matches.SingleOrDefault();
        }
        CAD_Assembly Parse(string json)=>(CAD_Assembly)ObjectPropertyColumns.DeserializeObject(json,typeof(CAD_Assembly));
        CAD_Assembly? Parent(string json)
        {
            var p=JObject.Parse(json)["MyParentAssembly"] as JObject;
            return p is null?null:new CAD_Assembly{AssemblyId=(string?)p["AssemblyId"],Name=(string?)p["Name"]};
        }
        var parents=records.ToDictionary(x=>x.Key,x=>Resolve(Parent(x.Value.Json),false));
        var oldParent=parents.GetValueOrDefault(id);var newParent=Resolve(model.MyParentAssembly);parents[id]=newParent;
        var changed=new Dictionary<string,CAD_Assembly>();
        CAD_Assembly Get(string key)
        {
            if(key==id)return model;
            if(!changed.TryGetValue(key,out var item)){item=Parse(records[key].Json);item.AssemblyId=key;changed.Add(key,item);}return item;
        }
        CAD_Assembly Ref(string key){var item=Get(key);return new(){AssemblyId=key,Name=item.Name,Version=item.Version,Description=item.Description,ConfigurationItemId=item.ConfigurationItemId,IsConfigurationItem=item.IsConfigurationItem,IsSubAssembly=item.IsSubAssembly};}
        if(oldParent is not null&&oldParent!=newParent)Get(oldParent).MySubassemblies.RemoveAll(x=>Resolve(x)==id);
        if(newParent is not null)
        {
            if(newParent==id)throw new InvalidOperationException("An assembly cannot be its own parent.");
            var parent=Get(newParent);parent.MySubassemblies.RemoveAll(x=>Resolve(x)==id);parent.MySubassemblies.Add(Ref(id));model.MyParentAssembly=Ref(newParent);model.IsSubAssembly=true;
        }
        var requested=new HashSet<string>();
        foreach(var child in model.MySubassemblies)
        {
            var childId=Resolve(child);
            child.IsSubAssembly=true;child.MyParentAssembly=Ref(id);
            if(childId is null)continue;
            if(childId==id||!requested.Add(childId))throw new InvalidOperationException("A subassembly cannot be repeated or refer to its own parent.");
            var previous=parents.GetValueOrDefault(childId);
            if(previous is not null&&previous!=id)Get(previous).MySubassemblies.RemoveAll(x=>Resolve(x)==childId);
            parents[childId]=id;var actual=Get(childId);actual.MyParentAssembly=Ref(id);actual.IsSubAssembly=true;child.AssemblyId=childId;
            if (child.ConfigurationItemId is { } configurationItemId)
            {
                actual.ConfigurationItemId = configurationItemId;
                actual.IsConfigurationItem = true;
            }
        }
        foreach(var childId in parents.Where(x=>x.Value==id&&!requested.Contains(x.Key)).Select(x=>x.Key).ToList())
        {parents[childId]=null;Get(childId).MyParentAssembly=null;Get(childId).IsSubAssembly=false;}
        foreach(var key in parents.Keys.Where(k=>k==id||changed.ContainsKey(k)))
        {
            var seen=new HashSet<string>();string? current=key;
            while(current is not null){if(!seen.Add(current))throw new InvalidOperationException("The assembly relationships would create a cycle.");current=parents.GetValueOrDefault(current);}
        }
        var files=new Dictionary<string,string>();
        foreach(var (key,item) in changed)
        {
            var json=ObjectPropertyColumns.SerializeObject(item);cmd.Parameters.Clear();cmd.CommandText="UPDATE CAD_Assembly SET DataJson=$json WHERE ProjectId=$p AND RecordId=$id";cmd.Parameters.AddWithValue("$json",json);cmd.Parameters.AddWithValue("$p",projectId);cmd.Parameters.AddWithValue("$id",key);cmd.ExecuteNonQuery();
            ObjectPropertyColumns.Save(db,tx,"CAD_Assembly","RecordId",key,item);files[records[key].Path]=json;
        }
        return files;
    }
}
