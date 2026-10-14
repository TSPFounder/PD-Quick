#nullable enable
namespace SE_Library;

/// <summary>Identity of a typed library object attached to a system; its properties live in its own table and JSON.</summary>
public sealed class SystemLibraryObject
{
    public string ID { get; set; } = "";
    public string Name { get; set; } = "";
    public string Library { get; set; } = "";
    public string TypeName { get; set; } = "";
    public string ObjectTable { get; set; } = "";
    public string JsonPath { get; set; } = "";
}
