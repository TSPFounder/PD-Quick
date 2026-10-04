using System;

namespace SE_Library;

/// <summary>A material in the Other category. Engineering properties are supplied for the specific material.</summary>
public class OtherMaterial : Material
{
    public OtherMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Other";
        MaterialCategory = MaterialCategoryEnum.Other;
    }
}
