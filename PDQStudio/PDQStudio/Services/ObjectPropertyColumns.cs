using System.Collections;
using System.Globalization;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace PDQStudio.Services;

/// <summary>Additive property columns. Existing keys/relations are owned by their store.
/// Complex values use JSON; scalar values remain individually queryable SQLite columns.</summary>
internal static class ObjectPropertyColumns
{
    internal static string SerializeObject(object model) => JsonConvert.SerializeObject(model, Formatting.Indented, Settings);
    internal static object DeserializeObject(string json, Type type) => JsonConvert.DeserializeObject(json, type, Settings)
        ?? throw new System.IO.InvalidDataException("The object properties are empty.");
    private static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = new PropertyResolver(),
        PreserveReferencesHandling = PreserveReferencesHandling.All,
        TypeNameHandling = TypeNameHandling.None,
        ObjectCreationHandling = ObjectCreationHandling.Auto,
        DateParseHandling = DateParseHandling.DateTime,
        Culture = CultureInfo.InvariantCulture,
        Converters = { new ActorConverter() }
    };
    private sealed class ActorConverter : JsonConverter
    {
        public override bool CanConvert(Type type) => type == typeof(SE_Library.Actor);
        public override bool CanWrite => false;
        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => throw new NotSupportedException();
        public override object? ReadJson(JsonReader reader, Type type, object? existing, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            var data = JObject.Load(reader);
            if (data["$ref"] is { } reference) return serializer.ReferenceResolver!.ResolveReference(serializer, reference.ToString());
            SE_Library.Actor actor = data["Type"]?.ToObject<SE_Library.ActorType>() switch {
                SE_Library.ActorType.Human => new SE_Library.HumanActor(""),
                SE_Library.ActorType.System => new SE_Library.SystemActor(""),
                SE_Library.ActorType.ExternalSystem => new SE_Library.ExternalSystemActor(""),
                _ => throw new JsonSerializationException("Unsupported actor type.") };
            using var contents = data.CreateReader(); serializer.Populate(contents, actor);
            return actor;
        }
    }
    internal static PropertyInfo[] Properties(Type type, string[] mapped)
    {
        var properties = new List<PropertyInfo>();
        var names = new HashSet<string>(mapped, StringComparer.Ordinal);
        // A specialized library class can hide an inherited property with a more specific type.
        // Use the most-derived declaration consistently for schema, save, and restore.
        for (var current = type; current is not null; current = current.BaseType)
            foreach (var property in current.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                if (property.CanRead && property.GetIndexParameters().Length == 0 && names.Add(property.Name))
                    properties.Add(property);
        return properties.ToArray();
    }
    private static bool Scalar(Type t) => t.IsEnum || t.IsPrimitive || t == typeof(string) ||
        t == typeof(decimal) || t == typeof(DateTime) || t == typeof(Guid);
    private static string Column(PropertyInfo p) =>
        p.Name == "RequirementId" ? "ObjectRequirementId" : Scalar(p.PropertyType) ? p.Name : p.Name + "Json";
    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
    public static void Ensure(SqliteConnection connection, string table, Type type, params string[] mapped)
    {
        using var transaction = connection.BeginTransaction();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var query = connection.CreateCommand())
        {
            query.Transaction = transaction;
            query.CommandText = $"PRAGMA table_info({Quote(table)})";
            using var reader = query.ExecuteReader();
            while (reader.Read()) columns.Add(reader.GetString(1));
        }
        foreach (var p in Properties(type, mapped))
        {
            if (!columns.Add(Column(p))) continue;
            var t = p.PropertyType;
            var sqlType = t.IsEnum || t == typeof(bool) || t == typeof(short) || t == typeof(int) || t == typeof(long)
                ? "INTEGER" : t == typeof(double) || t == typeof(float) ? "REAL" : "TEXT";
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"ALTER TABLE {Quote(table)} ADD COLUMN {Quote(Column(p))} {sqlType}";
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }
    public static void Save(SqliteConnection connection, SqliteTransaction transaction, string table, string key,
        string id, object model, params string[] mapped)
    {
        var properties = Properties(model.GetType(), mapped);
        if (properties.Length == 0) return;
        // One serializer session retains shared references across the JSON property columns.
        var serializer = JsonSerializer.Create(Settings);
        serializer.ReferenceResolver = new References(model);
        var complex = JObject.FromObject(properties.Where(p => !Scalar(p.PropertyType)).ToDictionary(p => p.Name, p => p.GetValue(model)), serializer);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"UPDATE {Quote(table)} SET " + string.Join(",", properties.Select((p,i) => $"{Quote(Column(p))}=$v{i}"))
            + $" WHERE {Quote(key)}=$id";
        command.Parameters.AddWithValue("$id", id);
        for (var i=0;i<properties.Length;i++)
        {
            var p=properties[i]; var value=p.GetValue(model);
            object stored = !Scalar(p.PropertyType) ? complex[p.Name]!.ToString(Formatting.None) :
                value is null ? DBNull.Value :
                p.PropertyType.IsEnum ? Convert.ToInt64(value) :
                value is DateTime date ? date.ToString("O",CultureInfo.InvariantCulture) :
                value is Guid guid ? guid.ToString() : value;
            command.Parameters.AddWithValue("$v"+i, stored);
        }
        if (command.ExecuteNonQuery()!=1) throw new InvalidOperationException("The object no longer exists.");
    }
    public static void Restore(SqliteConnection connection, string table, string key, string id, object model, params string[] mapped)
    {
        var properties=Properties(model.GetType(),mapped);
        if(properties.Length==0)return;
        using var command=connection.CreateCommand();
        command.CommandText=$"SELECT {string.Join(",",properties.Select(p=>Quote(Column(p))))} FROM {Quote(table)} WHERE {Quote(key)}=$id";
        command.Parameters.AddWithValue("$id",id);
        using var reader=command.ExecuteReader();
        if(!reader.Read())return;
        var json=new JObject();
        for(var i=0;i<properties.Length;i++)
        {
            if(reader.IsDBNull(i))continue; // Legacy rows retain their class defaults.
            var p=properties[i];
            var value=Scalar(p.PropertyType)?JToken.FromObject(reader.GetValue(i)):JToken.Parse(reader.GetString(i));
            if(value.Type==JTokenType.Null && p.GetSetMethod(true) is not null)
                p.SetValue(model,null);
            else json[p.Name]=value;
        }
        using var jsonReader=json.CreateReader();
        var serializer=JsonSerializer.Create(Settings);
        serializer.ReferenceResolver=new References(model);
        serializer.Populate(jsonReader,model);
    }
    // Persistence must restore immutable IDs/timestamps and get-only collection contents.
    // Never instantiate a type named in database JSON (TypeNameHandling.None).
    private sealed class PropertyResolver : DefaultContractResolver
    {
        protected override JsonObjectContract CreateObjectContract(Type type)
        {
            // Document methods reference optional Office COM assemblies. Persist properties
            // without asking Json.NET to inspect method callback signatures.
            if(typeof(SE_Library.RequirementsDocument).IsAssignableFrom(type))
            {
                var documentContract=new JsonObjectContract(type) { DefaultCreator=()=>Activator.CreateInstance(type)! };
                foreach(var property in type.GetProperties(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly).Where(IsDocumentMetadata)
                    .OrderBy(p => p.DeclaringType == type ? 0 : 1).GroupBy(p => p.Name).Select(g => g.First()))
                    documentContract.Properties.Add(CreateProperty(property,MemberSerialization.OptOut));
                return documentContract;
            }
            var contract=base.CreateObjectContract(type);
            if(type==typeof(CAD.CAD_Station))
                contract.DefaultCreator=()=>new CAD.CAD_Station("",CAD.CAD_Station.StationTypeEnum.Axial,0);
            return contract;
        }
        // Live Office automation objects are not document metadata and cannot be persisted.
        private static bool IsOfficeObject(Type type) => (type.Namespace?.StartsWith("Microsoft.Office", StringComparison.Ordinal) ?? false)
            || (type.IsGenericType && type.GetGenericArguments().Any(IsOfficeObject));
        private static bool IsDocumentMetadata(PropertyInfo p)
        {
            try { return p.CanRead && !IsOfficeObject(p.PropertyType) && p.GetIndexParameters().Length == 0; }
            catch (System.IO.FileNotFoundException) { return false; } // Optional Office interop property type.
        }
        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization serialization)
        {
            var result=base.CreateProperty(member,serialization);
            if(member is PropertyInfo p)
            {
                var field=p.DeclaringType?.GetField("<"+p.Name+">k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic);
                if(p.GetSetMethod(true) is not null)result.Writable=true;
                else if(field is not null && !typeof(IEnumerable).IsAssignableFrom(p.PropertyType) ||
                        field is not null && p.PropertyType==typeof(string))
                { result.Writable=true;result.ValueProvider=new FieldProvider(field!); }
            }
            return result;
        }
    }
    private sealed class References : IReferenceResolver
    {
        private readonly Dictionary<string,object> byId=new();
        private readonly Dictionary<object,string> byObject=new(System.Collections.Generic.ReferenceEqualityComparer.Instance);
        private int next;
        public References(object root){AddReference(this,"root",root);}
        public object ResolveReference(object context,string reference)=>byId.TryGetValue(reference,out var value)
            ?value:throw new JsonSerializationException("Unknown object reference: "+reference);
        public string GetReference(object context,object value)
        {
            if(byObject.TryGetValue(value,out var id))return id;
            id="object"+(++next);AddReference(context,id,value);return id;
        }
        public bool IsReferenced(object context,object value)=>byObject.ContainsKey(value);
        public void AddReference(object context,string reference,object value){byId[reference]=value;byObject[value]=reference;}
    }
    private sealed class FieldProvider(FieldInfo field) : IValueProvider
    {
        public object? GetValue(object target)=>field.GetValue(target);
        public void SetValue(object target,object? value)=>field.SetValue(target,value);
    }
}
