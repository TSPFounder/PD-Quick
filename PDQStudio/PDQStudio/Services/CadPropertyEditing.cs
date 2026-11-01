using System.Globalization;
using System.Reflection;

namespace PDQStudio.Services;
internal static class CadPropertyEditing
{
    public static bool IsScalar(Type type)
    {
        type=Nullable.GetUnderlyingType(type)??type;
        return type.IsPrimitive || type.IsEnum || type==typeof(string) || type==typeof(decimal) ||
            type==typeof(DateTime) || type==typeof(DateTimeOffset) || type==typeof(Guid) || type==typeof(Uri) || type==typeof(TimeSpan);
    }
    public static object? Parse(string text,Type type)
    {
        var nullable=Nullable.GetUnderlyingType(type);
        if(nullable is not null && string.IsNullOrWhiteSpace(text)) return null;
        type=nullable??type;
        if(type==typeof(string))return text;
        if(type.IsEnum)
        {
            var value=Enum.Parse(type,text,true);
            if(!Enum.IsDefined(type,value)) throw new ArgumentException("Choose one of the listed values.");
            return value;
        }
        if(type==typeof(Uri)) return string.IsNullOrWhiteSpace(text)?null:new Uri(text,UriKind.RelativeOrAbsolute);
        if(type==typeof(Guid))return Guid.Parse(text);
        if(type==typeof(DateTime))return DateTime.Parse(text,CultureInfo.InvariantCulture);
        if(type==typeof(DateTimeOffset))return DateTimeOffset.Parse(text,CultureInfo.InvariantCulture);
        if(type==typeof(TimeSpan))return TimeSpan.Parse(text,CultureInfo.InvariantCulture);
        return Convert.ChangeType(text,type,CultureInfo.InvariantCulture);
    }
    public static object Create(Type type)
    {
        type=Nullable.GetUnderlyingType(type)??type;
        if(type==typeof(string)) return "";
        if(type==typeof(Mathematics.Matrix))return new Mathematics.Matrix(3,3,1);
        if(type==typeof(CAD.CAD_Station))return new CAD.CAD_Station(Guid.NewGuid().ToString(),CAD.CAD_Station.StationTypeEnum.Axial,0);
        if(type.IsArray)return Array.CreateInstance(type.GetElementType()!,Enumerable.Repeat(0,type.GetArrayRank()).ToArray());
        if(type.IsInterface && type.IsGenericType && type.GetGenericArguments().Length==1)
            return Activator.CreateInstance(typeof(List<>).MakeGenericType(type.GetGenericArguments()))!;
        if(type.IsAbstract || type.IsInterface)throw new ArgumentException($"{type.Name} needs a concrete object type.");
        return Activator.CreateInstance(type) ?? throw new ArgumentException($"Cannot create {type.Name}.");
    }
    public static PropertyInfo[] Properties(Type type)=>type.GetProperties(BindingFlags.Instance|BindingFlags.Public)
        .Where(IsInspectable).OrderBy(p=>p.DeclaringType==type?0:1).GroupBy(p=>p.Name).Select(g=>g.First()).ToArray();
    /// <summary>Control object popups expose their own fields, without the inherited system aggregate.</summary>
    public static PropertyInfo[] SystemListItemProperties(Type type)
    {
        var properties = Properties(type);
        return type == typeof(SE_Library.Controller) || type == typeof(SE_Library.Plant)
            ? properties.Where(p => p.DeclaringType == type).ToArray()
            : properties;
    }
    private static bool IsInspectable(PropertyInfo p)
    {
        try { return p.CanRead && !(p.PropertyType.Namespace?.StartsWith("Microsoft.Office",StringComparison.Ordinal)??false) && p.GetIndexParameters().Length==0; }
        catch(System.IO.FileNotFoundException) { return false; }
    }
}
