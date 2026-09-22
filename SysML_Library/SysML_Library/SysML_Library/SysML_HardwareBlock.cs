using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SysML
{
    public sealed class SysML_HardwareBlock : SysML_Block
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        //
        //  Identification

        //
        //  Data

        //
        //  Owned & Owning Objects

        #endregion
        //  *****************************************************************************************


        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        // SYSML_HARDWAREBLOCK CONSTRUCTOR
        //  ************************************************************
        #region
        // MATLAB-compatible explicit overloads.

        /// <summary>Create a hardware block with name only.</summary>
        public SysML_HardwareBlock(string name)
            : base(SysML_BlockTypeEnum.Hardware, name, null) { }

        /// <summary>Create a hardware block with name and description — MATLAB-callable overload.</summary>
        public SysML_HardwareBlock(string name, string description)
            : base(SysML_BlockTypeEnum.Hardware, name,
                   string.IsNullOrEmpty(description) ? null : description) { }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region

        public string? Category { get; private set; }

        public double? MassKg { get; private set; }

        public double? PowerDrawWatts { get; private set; }

        public IList<string> Interfaces { get; } = new List<string>();

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region

        public void DefinePhysicalCharacteristics(string? category, double? massKg, double? powerDrawWatts)
        {
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
            MassKg = massKg;
            PowerDrawWatts = powerDrawWatts;
            Touch();
        }

        public void AddInterface(string interfaceName)
        {
            if (string.IsNullOrWhiteSpace(interfaceName))
            {
                return;
            }

            Interfaces.Add(interfaceName.Trim());
            Touch();
        }

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************
    }
}
