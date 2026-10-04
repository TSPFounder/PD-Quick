using System;

namespace SE_Library;

/// <summary>A material in the Coolant category. Engineering properties are supplied for the specific material.</summary>
public class CoolantMaterial : Material
{
    public CoolantMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Coolant";
        MaterialCategory = MaterialCategoryEnum.Coolant;
    }
}
