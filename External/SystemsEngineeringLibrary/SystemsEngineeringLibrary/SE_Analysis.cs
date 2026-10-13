using CAD;
using Documents;
using System;
using System.Collections.Generic;
using System.Text;
using static SE_Library.SE_Verification;

namespace SystemsEngineeringLibrary
{
    public class SE_Analysis
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        //
        //  Identification
        private String _Name;
        private String _ID;
        private String _Version;
        private String _Description;
        //
        //  Data
        //
        //  Analysis Tool
        private AnalysisToolEnum _MyTool;
        //
        //  Analysis Type
        private AnalysisTypeEnum _MyAnalysisType;
        //
        //  My Analysis Methodology
        private AnalysisMethodologyEnum _MyAnalysisMethodology;
        //
        //  Is Discrete
        private Boolean _IsDiscrete;
        //  
        //  Owned & Owning Objects
        //
        //  Documents
        //
        //  My Analysis Plan
        private SE_Document _MyAnalysisPlan;
        //
        //  My Analysis Report
        private SE_Document _MyAnalysisReport;
        //
        //  Models
        private CAD_Model _CurrentCAD_Model;
        private List<CAD_Model> _CAD_Models;
        //
        //  LiveScripts
        private EngineeringNotebook _CurrentLiveScript;
        private List<EngineeringNotebook> _MyLiveScripts;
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
        //  Analysis Tool Enumeration
        public enum AnalysisToolEnum
        {
            MatlabLivescript = 0,
            Simulink,
            Simscape,
            Fusion360,
            SolidWorks,
            Excel,
            DATCOM,
            DotNetCode,
            C_PlusPlusCode,
            Other
        }
        //
        //  Analysis Type
        public enum AnalysisTypeEnum
        {
            Structural = 0,
            Thermal,
            Fluids,
            Magnetic,
            RF,
            MotionStudy,
            Optical,
            Chemical,
            Performance,
            GDT,
            Electronic,
            Dynamics,
            Spectral,
            Risk,
            Cost,
            Needs,
            Other
        }
        //
        //  Methodology
        public enum AnalysisMethodologyEnum
        {
            FEA3D = 0,
            FEA2D,
            BulkProperties,
            Statistical,
            Other
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ANALYSIS CONSTRUCTOR
        //
        //  ************************************************************
        public SE_Analysis()
        {
            //  Verification Type
            //this.MyVerificationType = VerificationType.Analysis;
            //  Create Model Lists

            this.CAD_Models = new List<CAD_Model>();

            //this.DATCOM_Models = new List<DATCOM_Model>();

            this.MyLiveScripts = new List<EngineeringNotebook>();
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        //
        //  Identification
        //
        //  Name
        public String Name
        {
            set => _Name = value;
            get
            {
                return _Name;
            }
        }
        //
        //  ID
        public String ID
        {
            set => _ID = value;
            get
            {
                return _ID;
            }
        }
        //
        //  Version
        public String Version
        {
            set => _Version = value;
            get
            {
                return _Version;
            }
        }
        //
        //  Description
        public String Description
        {
            set => _Description = value;
            get { return _Description; }
        }
        //
        //  Data
        //
        //  Analysis Tool
        public AnalysisToolEnum MyTool
        {
            set => _MyTool = value;
            get
            {
                return _MyTool;
            }
        }
        //
        //  Analysis Type
        public AnalysisTypeEnum MyAnalysisType
        {
            set => _MyAnalysisType = value;
            get
            {
                return _MyAnalysisType;
            }
        }
        //
        //  My Analysis Methodology
        public AnalysisMethodologyEnum MyAnalysisMethodology
        {
            set => _MyAnalysisMethodology = value;
            get
            {
                return _MyAnalysisMethodology;
            }
        }
        //
        //  Is Discrete
        public Boolean IsDiscrete
        {
            set => _IsDiscrete = value;
            get
            {
                return _IsDiscrete;
            }
        }
        //  
        //  Owned & Owning Objects
        //
        //  Documents
        //
        //  My Analysis Plan
        public SE_Document MyAnalysisPlan
        {
            set => _MyAnalysisPlan = value;
            get
            {
                return _MyAnalysisPlan;
            }
        }
        //
        //  My Analysis Report
        public SE_Document MyAnalysisReport
        {
            set => _MyAnalysisReport = value;
            get
            {
                return _MyAnalysisReport;
            }
        }

        //
        //  CAD_Models
        public CAD_Model CurrentCAD_Model
        {
            set => _CurrentCAD_Model = value;
            get
            {
                return _CurrentCAD_Model;
            }
        }
        public List<CAD_Model> CAD_Models
        {
            set => _CAD_Models = value;
            get
            {
                return _CAD_Models;
            }
        }

        //
        //  LiveScripts
        public EngineeringNotebook CurrentLiveScript
        {
            set => _CurrentLiveScript = value;
            get
            {
                return _CurrentLiveScript;
            }
        }
        public List<EngineeringNotebook> MyLiveScripts
        {
            set => _MyLiveScripts = value;
            get
            {
                return _MyLiveScripts;
            }
        }
    }
    //  *****************************************************************************************


    //  *****************************************************************************************
    //  METHODS
    //
    //  ************************************************************

    //  *****************************************************************************************

}

