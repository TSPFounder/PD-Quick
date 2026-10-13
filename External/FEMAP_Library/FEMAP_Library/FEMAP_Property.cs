using System;
using System.Collections.Generic;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_PROPERTY
    //
    //  Section / thickness data shared by a group of elements of the same family.  The common
    //  values have their own properties; anything else goes in Values keyed by name.
    //  ************************************************************
    public class FEMAP_Property : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  FEMAP_PROPERTY CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Property() { }

        public FEMAP_Property(int femapId, string? name, FEMAP_Element.ElementFamilyEnum family,
                              FEMAP_Material? material = null) : base(femapId, name)
        {
            Family = family;
            Material = material;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.Property;
        public FEMAP_Element.ElementFamilyEnum Family { get; set; } = FEMAP_Element.ElementFamilyEnum.Other;
        //
        //  Owned & Owning Objects
        public FEMAP_Material? Material { get; set; }
        //
        //  Plane elements
        public double? Thickness { get; set; }
        //
        //  Line elements (bar / beam / rod section)
        public double? Area { get; set; }
        public double? I1 { get; set; }
        public double? I2 { get; set; }
        public double? I12 { get; set; }
        public double? TorsionalConstant { get; set; }
        //
        //  All families
        public double? NonStructuralMass { get; set; }
        //
        //  Mass elements: a lumped, direction-independent mass (FEMAP stores Mx, My and Mz)
        public double? Mass { get; set; }
        //
        //  Any other property values, keyed by name
        public Dictionary<string, double> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public static FEMAP_Property Plate(int femapId, string? name, FEMAP_Material material, double thickness) =>
            new(femapId, name, FEMAP_Element.ElementFamilyEnum.Plate, material) { Thickness = thickness };

        public static FEMAP_Property LumpedMass(int femapId, string? name, double mass) =>
            new(femapId, name, FEMAP_Element.ElementFamilyEnum.Mass) { Mass = mass };

        public static FEMAP_Property Solid(int femapId, string? name, FEMAP_Material material) =>
            new(femapId, name, FEMAP_Element.ElementFamilyEnum.Solid, material);

        public static FEMAP_Property Beam(int femapId, string? name, FEMAP_Material material,
                                          double area, double i1, double i2, double torsionalConstant, double i12 = 0.0) =>
            new(femapId, name, FEMAP_Element.ElementFamilyEnum.Beam, material)
            {
                Area = area,
                I1 = i1,
                I2 = i2,
                I12 = i12,
                TorsionalConstant = torsionalConstant
            };
        #endregion
        //  *****************************************************************************************
    }
}
