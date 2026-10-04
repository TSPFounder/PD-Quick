using System;

namespace SE_Library;

/// <summary>A material in the Hydraulic category. Engineering properties are supplied for the specific material.</summary>
public class HydraulicMaterial : Material
{
    public HydraulicMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Hydraulic";
        MaterialCategory = MaterialCategoryEnum.Hydraulic;
    }
}
