using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using Documents;
using System.IO;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    public class Material
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************

        //
        //  Material Data
        //
        //  Material Category
        //
        //  Mechanical Properties
        //
        //  State Of Matter
        //
        //  Thermal Properties
        //
        //  Electromagnetic Properties
        //
        //  Optical Properties

        //  Owned & Owning Objects
        //
        //  
        public struct MaterialPropertiesByTemp
        {
            //
            //  Temperature - °R
            private CAD_Parameter _Temperature;
            //
            //  Specific Heat - BTU/lbm-°R
            private CAD_Parameter _SpecificHeat;
            //
            //  Thermal Conductivity - BTU/ft-sec-°R
            private CAD_Parameter _ThermalConductivity;
            //
            //  Emissivity
            private CAD_Parameter _Emissivity;
            public MaterialPropertiesByTemp(Boolean TerminalCardFlag, CAD_Parameter Temperature, CAD_Parameter SpecificHeat, CAD_Parameter ThermalConductivity,
                                            CAD_Parameter Emissivity)
            {
                _Temperature = Temperature;
                _SpecificHeat = SpecificHeat;
                _ThermalConductivity = ThermalConductivity;
                _Emissivity = Emissivity;
            }
            //
            //  Public Variables
            public CAD_Parameter Temperature => _Temperature;
            public CAD_Parameter SpecificHeat => _SpecificHeat;
            public CAD_Parameter ThermalConductivity => _ThermalConductivity;
            public CAD_Parameter Emissivity => _Emissivity;
        }


        //  *****************************************************************************************


        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************

        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        //
        //  State of Matter
        public enum StateOfMatterEnum
        {
            Solid = 0,
            Liquid,
            Gas,
            Plasma
        }
        //
        //  Material Category
        public enum MaterialCategoryEnum
        {
            Metal = 0,
            Composite,
            Leather,
            Plastic,
            Glass,
            Wood,
            Paper,
            Cloth,
            Fuel,
            Coolant,
            Hydraulic,
            Other
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  MATERIAL CONSTRUCTOR
        //
        //  ************************************************************
        public Material()
        {
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        //
        //  Identification
        public String Name { get; set; }
        //
        //  ID
        public String ID { get; set; }
        //  Material Data
        //
        //  Material Category
        public MaterialCategoryEnum MaterialCategory { get; set; }
        //
        //  Mechanical Properties
        public CAD_Parameter DensityAtSTP { get; set; }
        //
        //  State Of Matter
        public StateOfMatterEnum StateOfMatter { get; set; }
        //
        //  Thermal Properties
        public CAD_Parameter MeltingPointInCelsiusAtSTP { get; set; }
        public CAD_Parameter VaporPointInCelsiusAtSTP { get; set; }
        /// <summary>Specific heat at constant pressure (Cp), evaluated at STP.</summary>
        public CAD_Parameter SpecificHeatPressureAtSTP { get; set; }
        /// <summary>Specific heat at constant volume (Cv), evaluated at STP.</summary>
        public CAD_Parameter SpecificHeatVolumeAtSTP { get; set; }
        //
        //  Electromagnetic Properties
        public CAD_Parameter ElectricalResistanceAtSTP { get; set; }
        //
        //  Optical Properties

        //  Owned & Owning Objects
        //
        //  
        public List<AtomicElement> MyElements { get; set; } = new();
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************

        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************

        //  *****************************************************************************************
    }
}
