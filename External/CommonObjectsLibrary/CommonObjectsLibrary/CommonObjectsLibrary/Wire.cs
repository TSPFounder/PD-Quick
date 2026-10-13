using System;
using CAD;
using Mathematics;
using SE_Library;

namespace CommonObjects
{
    public abstract class Wire
    {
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
        public ThreeDGeometry? WirePath { get; init; }

        public Double Length { get; private set; }

        public Double Diameter { get; private set; }

        public Material? Material { get; init; }

        public abstract WireCategory Category { get; }

        public Double CrossSectionArea => Diameter <= 0 ? 0 : Math.PI * Math.Pow(Diameter * 0.5, 2);

        public Double Volume => CrossSectionArea * Length;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public void SetLength(Double length) => Length = EnsureNonNegative(length, nameof(length));

        public void SetDiameter(Double diameter) => Diameter = EnsureNonNegative(diameter, nameof(diameter));

        public Double EstimateMass(Double density)
        {
            var validDensity = EnsureNonNegative(density, nameof(density));
            return Volume * validDensity;
        }

        public Double EstimateResistance(Double resistivity)
        {
            var area = CrossSectionArea;
            if (area <= 0)
            {
                return Double.PositiveInfinity;
            }

            return EnsureNonNegative(resistivity, nameof(resistivity)) * Length / area;
        }

        public override String ToString() => $"{Category} wire Ø{Diameter:0.###} x {Length:0.###}";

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
}
