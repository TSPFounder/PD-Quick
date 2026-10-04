using System;

namespace SE_Library;

/// <summary>A material in the Wood category. Engineering properties are supplied for the specific material.</summary>
public class WoodMaterial : Material
{
    public WoodMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Wood";
        MaterialCategory = MaterialCategoryEnum.Wood;
    }
}
