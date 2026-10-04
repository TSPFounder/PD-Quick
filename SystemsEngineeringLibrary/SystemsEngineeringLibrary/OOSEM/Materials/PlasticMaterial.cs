using System;

namespace SE_Library;

/// <summary>A material in the Plastic category. Engineering properties are supplied for the specific material.</summary>
public class PlasticMaterial : Material
{
    public PlasticMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Plastic";
        MaterialCategory = MaterialCategoryEnum.Plastic;
    }
}
