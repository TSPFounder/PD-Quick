using System;

namespace SE_Library;

/// <summary>A material in the Leather category. Engineering properties are supplied for the specific material.</summary>
public class LeatherMaterial : Material
{
    public LeatherMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Leather";
        MaterialCategory = MaterialCategoryEnum.Leather;
    }
}
