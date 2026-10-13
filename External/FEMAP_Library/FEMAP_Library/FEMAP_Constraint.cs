using System;

namespace FEMAP_Library
{
    public class FEMAP_Constraint : FEMAP_BoundaryCondition
    {
        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        //
        //  Degrees of freedom, combinable: TX | TY | TZ
        [Flags]
        public enum DOFEnum
        {
            None = 0,
            TX = 1,
            TY = 2,
            TZ = 4,
            RX = 8,
            RY = 16,
            RZ = 32,
            AllTranslations = TX | TY | TZ,
            AllRotations = RX | RY | RZ,
            All = AllTranslations | AllRotations
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_CONSTRAINT CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Constraint() { }

        public FEMAP_Constraint(int femapId, string? name, DOFEnum dofs) : base(femapId, name)
        {
            DOFs = dofs;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.Constraint;
        public DOFEnum DOFs { get; set; } = DOFEnum.None;
        public bool IsFixed => DOFs == DOFEnum.All;
        public bool IsPinned => DOFs == DOFEnum.AllTranslations;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public bool Constrains(DOFEnum dof) => (DOFs & dof) == dof;

        public static FEMAP_Constraint Fixed(int femapId = 0, string? name = "Fixed") =>
            new(femapId, name, DOFEnum.All);

        public static FEMAP_Constraint Pinned(int femapId = 0, string? name = "Pinned") =>
            new(femapId, name, DOFEnum.AllTranslations);
        //
        //  Symmetry about the plane normal to the given translation (e.g. TX = YZ-plane symmetry)
        public static FEMAP_Constraint Symmetry(DOFEnum normalTranslation, int femapId = 0, string? name = "Symmetry")
        {
            DOFEnum rotations = normalTranslation switch
            {
                DOFEnum.TX => DOFEnum.RY | DOFEnum.RZ,
                DOFEnum.TY => DOFEnum.RX | DOFEnum.RZ,
                DOFEnum.TZ => DOFEnum.RX | DOFEnum.RY,
                _ => throw new ArgumentException("Symmetry needs exactly one of TX, TY or TZ.", nameof(normalTranslation))
            };
            return new(femapId, name, normalTranslation | rotations);
        }
        #endregion
        //  *****************************************************************************************
    }
}
