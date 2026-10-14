using System.IO;
using System.Reflection;
using System.Text.Json;

namespace PDQStudio.Services;

public sealed record SystemLibraryDefinition(string Name, string Assembly);
public sealed record SystemLibraryType(string Library, Type Type)
{
    public string Name => Type.Name;
    public override string ToString() => Name;
}

/// <summary>The packaged catalog reflects the portable bundle, not machine-wide installations.</summary>
public static class SystemLibraryCatalog
{
    public static IReadOnlyList<SystemLibraryDefinition> Load(string? path = null) =>
        JsonSerializer.Deserialize<List<SystemLibraryDefinition>>(File.ReadAllText(path ??
            Path.Combine(AppContext.BaseDirectory, "SystemLibraries.json")))
        ?? throw new InvalidDataException("The system library catalog is empty.");

    public static IReadOnlyList<SystemLibraryType> Types(SystemLibraryDefinition library)
    {
        var assembly = Assembly.Load(new AssemblyName(library.Assembly));
        return assembly.GetExportedTypes().Where(IsObjectType)
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.FullName).Select(t => new SystemLibraryType(library.Name, t)).ToList();
    }

    public static bool IsObjectType(Type type) => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
        && !typeof(Delegate).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) is not null
        && type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Any(p => p.CanRead && p.GetIndexParameters().Length == 0);
}
