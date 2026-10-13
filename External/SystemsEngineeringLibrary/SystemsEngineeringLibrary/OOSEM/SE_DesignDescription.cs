#nullable enable

using System;
using System.Collections.Generic;

using Mathematics;
using CAD;
using SE_Library;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Documents;

    /// <summary>
    /// A Systems Engineering Design Description document.
    /// Refactored from DWM_DesignDescription and renamed to SE_DesignDescription.
    /// </summary>
    public class SE_DesignDescription : SE_Document
    {
        // --------------------------------------------------------------------
        // Enums
        // --------------------------------------------------------------------

        public enum DesignDescriptionTypeEnum
        {
            Structural = 0,
            Controls,
            Sensors,
            ThermalManagement,
            Optical,
            RF,
            Other
        }

        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------

        public SE_DesignDescription() { }

        // --------------------------------------------------------------------
        // Properties
        // --------------------------------------------------------------------

        /// <summary>
        /// Indicates the specialized design domain of this document.
        /// </summary>
        public DesignDescriptionTypeEnum DesignDescriptionType { get; set; }
    }

