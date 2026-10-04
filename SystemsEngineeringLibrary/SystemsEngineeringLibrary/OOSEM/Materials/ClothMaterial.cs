using System;

namespace SE_Library;

/// <summary>A material in the Cloth category. Engineering properties are supplied for the specific material.</summary>
public class ClothMaterial : Material
{
    public ClothMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Cloth";
        MaterialCategory = MaterialCategoryEnum.Cloth;
    }
}
