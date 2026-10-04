using System;

namespace SE_Library;

/// <summary>A material in the Paper category. Engineering properties are supplied for the specific material.</summary>
public class PaperMaterial : Material
{
    public PaperMaterial()
    {
        ID = Guid.NewGuid().ToString();
        Name = "Paper";
        MaterialCategory = MaterialCategoryEnum.Paper;
    }
}
