namespace SE_Library;

public sealed class WBS_Element
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string WbsId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Code { get; set; } = "";
    public MissionElement.ElementTypeEnum ElementType { get; set; } = MissionElement.ElementTypeEnum.Other;
    /// <summary>Hierarchy depth; 1.0 is the standard root and L is an appendix prefix.</summary>
    public int Level => string.IsNullOrWhiteSpace(Code) ? 0 : Code == "1.0" ? 1
        : Code.Split('.').Length - (Code.StartsWith("L.", StringComparison.Ordinal) ? 1 : 0);
    public override string ToString() => $"{Code}  {Name} ({ElementType})";
}
