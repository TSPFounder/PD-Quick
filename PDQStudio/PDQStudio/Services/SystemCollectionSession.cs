using System.Collections;

namespace PDQStudio.Services;

internal sealed class SystemCollectionSession
{
    private readonly object[] initial;
    public Type ItemType { get; }
    public List<object> Items { get; } = new();
    public SystemCollectionSession(Type itemType, IEnumerable items)
    {
        ItemType = itemType;
        initial = items.Cast<object>().Select(Clone).ToArray();
        Reset();
    }
    public static object Clone(object item) => ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(item), item.GetType());
    public static string Identity(object item)
    {
        var id = CadPropertyEditing.Properties(item.GetType()).FirstOrDefault(p => p.Name is "ID" or "Id")?.GetValue(item)?.ToString();
        return string.IsNullOrWhiteSpace(id) ? ObjectPropertyColumns.SerializeObject(item) : item.GetType().FullName + ":" + id;
    }
    public void Add(object item)
    {
        if (!ItemType.IsInstanceOfType(item)) throw new ArgumentException("Choose an object of type " + ItemType.Name + ".");
        if (Items.Any(existing => Identity(existing) == Identity(item))) throw new ArgumentException("This object is already in the list.");
        Items.Add(Clone(item));
    }
    public void Replace(int index, object item)
    {
        if (!ItemType.IsInstanceOfType(item)) throw new ArgumentException("The edited object has an incompatible type.");
        if (Items.Where((_, i) => i != index).Any(existing => Identity(existing) == Identity(item))) throw new ArgumentException("Another item already has this identifier.");
        Items[index] = Clone(item);
    }
    public void Reset() { Items.Clear(); Items.AddRange(initial.Select(Clone)); }
    public void ApplyTo(IList target)
    {
        var replacements = Items.Select(Clone).ToArray();
        if (target.IsReadOnly || target.IsFixedSize) throw new InvalidOperationException("This collection cannot be changed.");
        target.Clear(); foreach (var item in replacements) target.Add(item);
    }
}
