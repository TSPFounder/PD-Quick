using System;
using System.Collections.Generic;
using SE_Library;


namespace MissionsNamespace
{
    public class ScenarioDesigner
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        //
        //  Identification
        private Boolean _IsUAV_ToolboxScenarioDesigner;
        //
        //  Data

        //
        //  Owned & Owning Objects
        private MissionScenario _CurrentScenario;
        private List<MissionScenario> _Scenarios;
        //
        //  Controls
        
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


        //  *****************************************************************************************
        //  SCENARIODESIGNER CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public ScenarioDesigner()
        {
            
            this.Scenarios = new List<MissionScenario>();
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Identification
        //
        //  Is UAV Toolbox Scenario
        public Boolean IsUAV_ToolboxScenarioDesigner
        {
            set => _IsUAV_ToolboxScenarioDesigner = value;
            get { return _IsUAV_ToolboxScenarioDesigner; }
        }
        //
        //  Owned & Owning Objects
        //
        //  Current Scenario
        public MissionScenario CurrentScenario
        {
            set => _CurrentScenario = value;
            get { return _CurrentScenario; }
        }
        //
        //  Scenarios
        public List<MissionScenario> Scenarios
        {
            set => _Scenarios = value;
            get { return _Scenarios; }
        }
       
        //  ************************************************************
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public MissionScenario CreateScenario(String myName)
        {
            this.CurrentScenario = new MissionScenario();
            this.CurrentScenario.Name = myName;
            this.Scenarios.Add(this.CurrentScenario);
            return this.CurrentScenario;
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
