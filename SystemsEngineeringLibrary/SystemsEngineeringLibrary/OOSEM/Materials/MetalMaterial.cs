using System;

namespace SE_Library;

/// <summary>A material in the Metal category. Engineering properties are supplied for the specific material.</summary>
public class MetalMaterial : Material
{
    public MetalMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Metal";
        MaterialCategory = MaterialCategoryEnum.Metal;
    }
}
