using System;
using System.Collections.Generic;
using CAD;

namespace Structures
{
    public class StructuralCase : StructuralElement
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
        //  Dimensions
        private CAD_Dimension _Length, _Width, _Height;
        private CAD_Dimension _DefaultFilletRadius;
        //
        //  Dimension List
        private List<CAD_Dimension> _MyDimensions;
        //
        //  Owned & Owning Objects
        //
        //  Features
        private List<CAD_Feature> _MyFeatures;
        //  Mounting Pins
        private CAD_Feature _CurrentMountingPin;
        //
        //  Structural Elements
        private StructuralElement _CurrentStructuralElement;
        private List<StructuralElement> _MyStructuralElements;
        //
        //  Fasteners
        private Fastener _CurrentFastener;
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
        //  STRUCTURALCASE CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public StructuralCase()
        {
            //  Create Lists
            this.MyDimensions = new List<CAD_Dimension>();
            this.MyStructuralElements = new List<StructuralElement>();
            //this.MyScenarios = new List<MissionScenario>();
            this.MyFeatures = new List<CAD_Feature>();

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
        //  Data
        //
        //  Dimensions
        //
        //  Length
        public CAD_Dimension Length
        {
            set
            { 
                _Length = value;
                this.MyDimensions.Add(_Length);
            }
            get { return _Length; }
        }
        //
        //  Width
        public CAD_Dimension Width
        {
            set
            {
                _Width = value;
                this.MyDimensions.Add(_Width);
            }
            get { return _Width; }
        }
        //
        //  Height
        public CAD_Dimension Height
        {
            set 
            {
                _Height = value;
                this.MyDimensions.Add(_Height);
            }
            get { return _Height; }
        }
        //
        //  Default Fillet Radius
        public CAD_Dimension DefaultFilletRadius
        {
            set 
            { 
                _DefaultFilletRadius = value;
                this.MyDimensions.Add(_DefaultFilletRadius);
            }
            get { return _DefaultFilletRadius; }
        }
        //
        //  Dimension List
        public List<CAD_Dimension> MyDimensions
        {
            set => _MyDimensions = value;
            get { return _MyDimensions; }
        }
        //
        //  Owned & Owning Objects
        //
        //  Current Mounting Pin
        public CAD_Feature CurrentMountingPin
        {
            set => _CurrentMountingPin = value;
            get { return _CurrentMountingPin; }
        }
        //
        //  Structural Elements
        public StructuralElement CurrentStructuralElement
        {
            set => _CurrentStructuralElement = value;
            get { return _CurrentStructuralElement; }
        }
       public List<StructuralElement> MyStructuralElements
        {
            set => _MyStructuralElements = value;
            get { return _MyStructuralElements; }
        }
        //
        //  Fasteners
        public Fastener CurrentFastener
        {
            set => _CurrentFastener = value;
            get { return _CurrentFastener; }
        }
        public List<CAD_Feature> MyFeatures
        {
            set => _MyFeatures = value;
            get { return _MyFeatures; }
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Add a Mounting Pin
        public CAD_Feature AddMountingPin()
        {
            this.CurrentMountingPin = new CAD_Feature();
            this.MyFeatures.Add(this.CurrentMountingPin);
            return this.CurrentMountingPin;
        }
        //
        //  Add a Fastener
        public Fastener AddFastener()
        {
            this.CurrentFastener = new Fastener();
            this.MyStructuralElements.Add(CurrentFastener);
            return this.CurrentFastener;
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
