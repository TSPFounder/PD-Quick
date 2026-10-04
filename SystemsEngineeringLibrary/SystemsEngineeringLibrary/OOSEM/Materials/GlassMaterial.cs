using System;

namespace SE_Library;

/// <summary>A material in the Glass category. Engineering properties are supplied for the specific material.</summary>
public class GlassMaterial : Material
{
    public GlassMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Glass";
        MaterialCategory = MaterialCategoryEnum.Glass;
    }
}
