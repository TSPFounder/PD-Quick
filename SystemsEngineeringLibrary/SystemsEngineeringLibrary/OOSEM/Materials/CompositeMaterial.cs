using System;

namespace SE_Library;

/// <summary>A material in the Composite category. Engineering properties are supplied for the specific material.</summary>
public class CompositeMaterial : Material
{
    public CompositeMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Composite";
        MaterialCategory = MaterialCategoryEnum.Composite;
    }
}
