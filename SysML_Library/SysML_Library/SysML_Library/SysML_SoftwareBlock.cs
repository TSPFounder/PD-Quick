using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SysML
{
    public sealed class SysML_SoftwareBlock : SysML_Block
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


        // SYSML_SOFTWAREBLOCK CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public SysML_SoftwareBlock(string name, string? description = null)
            : base(SysML_BlockTypeEnum.Software, name, description)
        {
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region

        public string? Version { get; private set; }

        public string? TechnologyStack { get; private set; }

        public IList<string> Interfaces { get; } = new List<string>();

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region

        public void DescribeImplementation(string? version, string? techStack)
        {
            Version = string.IsNullOrWhiteSpace(version) ? null : version.Trim();
            TechnologyStack = string.IsNullOrWhiteSpace(techStack) ? null : techStack.Trim();
            Touch();
        }

        public void AddInterface(string contractName)
        {
            if (string.IsNullOrWhiteSpace(contractName))
            {
                return;
            }

            Interfaces.Add(contractName.Trim());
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
