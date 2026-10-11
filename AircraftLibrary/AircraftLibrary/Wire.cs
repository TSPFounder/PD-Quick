using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using System.IO;
using System.Reflection.PortableExecutable;
using AircraftObjects;

namespace Structure
{
    public abstract class Wire
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private ThreeDGeometry? _WirePath;
        private Double _Length;
        private Double _Diameter;
        private Material? _Material;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum WireCategory
        {
            Structural = 0,
            Electrical
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public ThreeDGeometry? WirePath
        {
            set => _WirePath = value;
            get { return _WirePath; }
        }

        public Double Length
        {
            set => _Length = EnsureNonNegative(value, nameof(Length));
            get { return _Length; }
        }

        public Double Diameter
        {
            set => _Diameter = EnsureNonNegative(value, nameof(Diameter));
            get { return _Diameter; }
        }

        public Material? Material
        {
            set => _Material = value;
            get { return _Material; }
        }

        public abstract WireCategory Category { get; }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        protected static Double EnsureNonNegative(Double value, String parameterName)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Value cannot be negative.");
            }

            return value;
        }
        #endregion
        //  *****************************************************************************************
    }

    public sealed class ElectricalWire : Wire
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private Double _Resistance;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public Double Resistance
        {
            set => _Resistance = EnsureNonNegative(value, nameof(Resistance));
            get { return _Resistance; }
        }

        public override WireCategory Category => WireCategory.Electrical;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public Double CalculateVoltageDrop(Double current)
        {
            EnsureNonNegative(current, nameof(current));
            return current * Resistance;
        }
        #endregion
        //  *****************************************************************************************
    }

    public sealed class StructuralWire : Wire
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private Double _MaximumLoad;
        private Double _ElasticStretchRatio;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public Double MaximumLoad
        {
            set => _MaximumLoad = EnsureNonNegative(value, nameof(MaximumLoad));
            get { return _MaximumLoad; }
        }

        public Double ElasticStretchRatio
        {
            set => _ElasticStretchRatio = EnsureNonNegative(value, nameof(ElasticStretchRatio));
            get { return _ElasticStretchRatio; }
        }

        public override WireCategory Category => WireCategory.Structural;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public Boolean CanLift(Double load)
        {
            EnsureNonNegative(load, nameof(load));
            return load <= MaximumLoad;
        }

        public Double EstimateStretch(Double load)
        {
            EnsureNonNegative(load, nameof(load));
            return load * ElasticStretchRatio;
        }
        #endregion
        //  *****************************************************************************************
    }
}
