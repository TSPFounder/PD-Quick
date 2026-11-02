using CAD;
using DATCOM;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO;

namespace PDQStudio.Services;

/// <summary>Versioned DATCOM persistence; concrete namelist types are selected only from the installed library.</summary>
internal static class DatcomModelSerialization
{
    private static readonly IReadOnlyDictionary<string,Type> Types=typeof(DATCOM_Namelist).Assembly.GetTypes()
        .Where(t=>t.IsPublic && !t.IsAbstract && typeof(DATCOM_Namelist).IsAssignableFrom(t) && t.Name.StartsWith("DATCOM_",StringComparison.Ordinal) && t.GetConstructor(Type.EmptyTypes)!=null)
        .ToDictionary(t=>t.Name,StringComparer.Ordinal);
    private static readonly JsonSerializerSettings NamelistSettings=new() {TypeNameHandling=TypeNameHandling.None,PreserveReferencesHandling=PreserveReferencesHandling.All,Converters={new ParameterValueConverter()}};
    public static IEnumerable<Type> NamelistTypes=>Types.Values.OrderBy(t=>t.Name);
    public static DATCOM_Model Clone(DATCOM_Model model)=>Deserialize(Serialize(model));
    public static string Serialize(DATCOM_Model model)
    {
        var all=model.Namelists.ToArray();
        var entries=new JArray();
        foreach(var item in all)
        {
            if(!Types.TryGetValue(item.GetType().Name,out var type) || type!=item.GetType()) throw new InvalidDataException("Unsupported DATCOM namelist type: "+item.GetType().Name);
            entries.Add(new JObject { ["Type"]=type.Name,["Data"]=JsonConvert.SerializeObject(item,NamelistSettings) });
        }
        var current=Array.IndexOf(all,model.CurrentNamelist);
        if(model.CurrentNamelist is not null && current<0)throw new InvalidDataException("The current namelist must belong to the model's namelist collection.");
        var root=JObject.Parse(ObjectPropertyColumns.SerializeObject(model));
        // Reference IDs in ModelJson belong to a separate JSON graph from the per-namelist entries.
        if(root["Namelists"] is JObject collection) collection["$values"]=new JArray(); else root["Namelists"]=new JArray();
        root["CurrentNamelist"]=JValue.CreateNull();
        return new JObject {["DatcomFormat"]=1,["Model"]=root,["Namelists"]=entries,["CurrentNamelistIndex"]=current}.ToString(Formatting.None);
    }
    public static DATCOM_Model Deserialize(string json)
    {
        var root=JObject.Parse(json);
        if(root["DatcomFormat"] is null) return (DATCOM_Model)ObjectPropertyColumns.DeserializeObject(json,typeof(DATCOM_Model));
        if((int?)root["DatcomFormat"]!=1 || root["Model"] is not JObject modelJson || root["Namelists"] is not JArray entries) throw new InvalidDataException("Invalid or unsupported DATCOM model format.");
        var model=(DATCOM_Model)ObjectPropertyColumns.DeserializeObject(modelJson.ToString(Formatting.None),typeof(DATCOM_Model));
        foreach(var entry in entries)
        {
            var name=(string?)entry["Type"];var data=(string?)entry["Data"];
            if(name is null || data is null || !Types.TryGetValue(name,out var type))throw new InvalidDataException("Unsupported or missing DATCOM namelist type: "+name);
            var item=JsonConvert.DeserializeObject(data,type,NamelistSettings) as DATCOM_Namelist ?? throw new InvalidDataException("Invalid DATCOM namelist.");
            model.Namelists.Add(item);
        }
        var index=(int?)root["CurrentNamelistIndex"]??-1;
        if(index < -1 || index>=model.Namelists.Count)throw new InvalidDataException("Invalid current namelist index.");
        if(index>=0)typeof(DATCOM_Model).GetProperty(nameof(DATCOM_Model.CurrentNamelist))!.SetValue(model,model.Namelists[index]);
        return model;
    }
    private sealed class ParameterValueConverter : JsonConverter<CAD_ParameterValue>
    {
        public override void WriteJson(JsonWriter writer,CAD_ParameterValue? value,JsonSerializer serializer)
        {
            if(value is null){writer.WriteNull();return;}

            object? raw=value.ValueType switch {
                CAD_ParameterValue.ParameterValueTypeEnum.Double => value.TryGetDouble(out var d)?d:null,
                CAD_ParameterValue.ParameterValueTypeEnum.Single => value.TryGetSingle(out var f)?f:null,
                CAD_ParameterValue.ParameterValueTypeEnum.Int16 => value.TryGetInt16(out var s)?s:null,
                CAD_ParameterValue.ParameterValueTypeEnum.Int32 => value.TryGetInt32(out var i)?i:null,
                CAD_ParameterValue.ParameterValueTypeEnum.Int64 => value.TryGetInt64(out var l)?l:null,
                CAD_ParameterValue.ParameterValueTypeEnum.Boolean => value.TryGetBoolean(out var b)?b:null,
                CAD_ParameterValue.ParameterValueTypeEnum.String => value.TryGetString(out var text)?text:null,
                _ => throw new JsonSerializationException("Object-valued DATCOM parameters are not supported.")};
            writer.WriteStartObject();writer.WritePropertyName("ValueType");writer.WriteValue((int)value.ValueType);writer.WritePropertyName("Raw");serializer.Serialize(writer,raw);writer.WritePropertyName("Parameter");serializer.Serialize(writer,value.Parameter);writer.WriteEndObject();
        }
        public override CAD_ParameterValue? ReadJson(JsonReader reader,Type objectType,CAD_ParameterValue? existingValue,bool hasExistingValue,JsonSerializer serializer)
        {
            if(reader.TokenType==JsonToken.Null)return null;
            var obj=JObject.Load(reader);var type=(CAD_ParameterValue.ParameterValueTypeEnum)((int?)obj["ValueType"] ?? throw new JsonSerializationException("Missing parameter value type."));
            if(!Enum.IsDefined(type) || type==CAD_ParameterValue.ParameterValueTypeEnum.Object)throw new JsonSerializationException("Unsupported parameter value type.");
            var owner=obj["Parameter"]?.Type==JTokenType.Null ? null : obj["Parameter"]?.ToObject<CAD_Parameter>(serializer);var result=new CAD_ParameterValue(type,owner);var raw=obj["Raw"];
            if(raw is not null && raw.Type!=JTokenType.Null && !result.TrySetFromString(Convert.ToString(((JValue)raw).Value,System.Globalization.CultureInfo.InvariantCulture)))throw new JsonSerializationException("Invalid DATCOM parameter value.");
            return result;
        }
    }
}
