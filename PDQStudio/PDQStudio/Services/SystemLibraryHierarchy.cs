using System.Collections.ObjectModel;
using SE_Library;

namespace PDQStudio.Services;

/// <summary>A detached draft; IDs are allocated once so a failed save can be retried safely.</summary>
public sealed class SystemLibraryNode
{
    public SE_System System { get; internal set; }
    public SystemLibraryType? ObjectType { get; }
    public object? Model { get; }
    public bool IsExisting { get; }
    public ObservableCollection<SystemLibraryNode> Children { get; } = [];
    public string Label => $"{System.Name} ({ObjectType?.Name ?? System.SystemType.ToString()})";

    public SystemLibraryNode(string name, SE_System.SystemTypeEnum kind, SystemLibraryType? objectType = null, object? model = null)
    {
        ObjectType = objectType; Model = model;
        System = model as SE_System ?? new SE_System();
        System.ID = Guid.NewGuid().ToString(); System.Name = name; System.SystemType = kind;
        System.MyUsers ??= [];
    }
    public SystemLibraryNode(SE_System existing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(existing.ID);
        System=existing;IsExisting=true;
    }

    public static void Validate(SystemLibraryNode root)
    {
        var seen = new HashSet<SystemLibraryNode>(ReferenceEqualityComparer.Instance);
        var ids = new HashSet<string>();
        void Visit(SystemLibraryNode node, int depth)
        {
            if (!seen.Add(node) || !ids.Add(node.System.ID!)) throw new ArgumentException("A hierarchy cannot contain cycles or repeated nodes.");
            if (string.IsNullOrWhiteSpace(node.System.ID) || string.IsNullOrWhiteSpace(node.System.Name)) throw new ArgumentException("Give every item a name.");
            if (depth > 30) throw new ArgumentException("The hierarchy may have at most 30 levels.");
            var expected = depth == 1 ? SE_System.SystemTypeEnum.SoI : depth == 2 ? SE_System.SystemTypeEnum.ConfigurationItem : SE_System.SystemTypeEnum.Subsystem;
            if (!node.IsExisting && node.System.SystemType != expected) throw new ArgumentException("Use a SoI root, Configuration Items below it, and Subsystems below each Configuration Item.");
            if (node.ObjectType is { } item && (node.Model?.GetType() != item.Type || !SystemLibraryCatalog.IsObjectType(item.Type)))
                throw new ArgumentException("The library object does not match its selected class.");
            foreach (var child in node.Children) Visit(child, depth + 1);
        }
        Visit(root, 1);
    }
}
