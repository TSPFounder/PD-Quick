using System;
using CAD;
using SE_Library;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_MATERIAL
    //
    //  Analysis material card.  Values are in the model's system of units; no conversion is
    //  applied when copying from an SE_Library.Material.
    //  ************************************************************
    public class FEMAP_Material : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum MaterialTypeEnum
        {
            Isotropic = 0,
            Orthotropic2D,
            Orthotropic3D,
            Anisotropic2D,
            Anisotropic3D,
            HyperElastic,
            Fluid,
            Other
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_MATERIAL CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Material() { }

        public FEMAP_Material(int femapId, string? name = null,
                              MaterialTypeEnum type = MaterialTypeEnum.Isotropic) : base(femapId, name)
        {
            MaterialType = type;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.Material;
        public MaterialTypeEnum MaterialType { get; set; } = MaterialTypeEnum.Isotropic;
        //
        //  Stiffness (isotropic)
        public double? YoungsModulus { get; set; }
        public double? ShearModulus { get; set; }
        public double? PoissonsRatio { get; set; }
        //
        //  Mass
        public double? Density { get; set; }
        //
        //  Thermal
        public double? ThermalExpansion { get; set; }
        public double? ReferenceTemperature { get; set; }
        public double? ThermalConductivity { get; set; }
        public double? SpecificHeat { get; set; }
        //
        //  Stress Limits
        public double? TensionLimit { get; set; }
        public double? CompressionLimit { get; set; }
        public double? ShearLimit { get; set; }
        //
        //  Owned & Owning Objects
        //
        //  Engineering material this card was derived from
        public Material? SourceMaterial { get; set; }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Build a material card from the systems-engineering material record
        public static FEMAP_Material FromSEMaterial(Material source, int femapId = 0)
        {
            ArgumentNullException.ThrowIfNull(source);
            return new FEMAP_Material(femapId, source.Name)
            {
                SourceMaterial = source,
                Density = ValueOf(source.DensityAtSTP),
                SpecificHeat = ValueOf(source.SpecificHeatPressureAtSTP)
            };
        }
        //
        //  For an isotropic material, any two of E, G and nu determine the third
        public void CompleteIsotropicConstants()
        {
            if (MaterialType != MaterialTypeEnum.Isotropic) return;

            if (ShearModulus is null && YoungsModulus is double e && PoissonsRatio is double nu)
                ShearModulus = e / (2.0 * (1.0 + nu));
            else if (PoissonsRatio is null && YoungsModulus is double e2 && ShearModulus is double g && g != 0)
                PoissonsRatio = e2 / (2.0 * g) - 1.0;
            else if (YoungsModulus is null && ShearModulus is double g2 && PoissonsRatio is double nu2)
                YoungsModulus = 2.0 * g2 * (1.0 + nu2);
        }

        private static double? ValueOf(CAD_Parameter? parameter) =>
            parameter is not null && parameter.TryGetDouble(out var value) ? value : null;
        #endregion
        //  *****************************************************************************************
    }
}
