using System;

namespace SE_Library;

/// <summary>A material in the Fuel category. Engineering properties are supplied for the specific material.</summary>
public class FuelMaterial : Material
{
    public FuelMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Fuel";
        MaterialCategory = MaterialCategoryEnum.Fuel;
    }
}
