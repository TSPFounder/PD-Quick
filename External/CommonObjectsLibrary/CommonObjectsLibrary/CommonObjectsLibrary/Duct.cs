using System;
using CAD;
using Mathematics;
using SE_Library;

namespace CommonObjects
{
    public class Duct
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
        //  Cross Section Type
        public enum CrossSectionTypeEnum
        {
            Square = 0,
            Rectangular,
            Circular,
            Oval,
            Other
        }
        //
        //  Dimensions
        public CAD_Dimension Length { get; } = new CAD_Dimension();

        public CAD_Dimension Width { get; } = new CAD_Dimension();

        public CAD_Dimension Diameter { get; } = new CAD_Dimension();

        public CAD_Dimension MajorAxis { get; } = new CAD_Dimension();

        public CAD_Dimension MinorAxis { get; } = new CAD_Dimension();

        public CAD_Dimension WallThickness { get; } = new CAD_Dimension();

        public CAD_Dimension Height { get; } = new CAD_Dimension();

        //
        //  Performance
        public Double MaxPressure { get; private set; }

        public CrossSectionTypeEnum CrossSectionType { get; private set; } = CrossSectionTypeEnum.Rectangular;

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
        //  PROPERTIES
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public void ConfigureRectangular(CAD_Dimension width, CAD_Dimension height, CAD_Dimension length, CAD_Dimension wallThickness )
        {
            CrossSectionType = CrossSectionTypeEnum.Rectangular;
            Width.DimensionNominalValue = width.DimensionNominalValue;
            Height.DimensionNominalValue = height.DimensionNominalValue;
            Length.DimensionNominalValue = length.DimensionNominalValue;
            WallThickness.DimensionNominalValue = wallThickness.DimensionNominalValue;
        }

        public void ConfigureCircular(CAD_Dimension diameter, CAD_Dimension length, CAD_Dimension wallThickness )
        {
            CrossSectionType = CrossSectionTypeEnum.Circular;

            Diameter.DimensionNominalValue = EnsurePositive(diameter.DimensionNominalValue, nameof(diameter)); 
            Width.DimensionNominalValue = Diameter.DimensionNominalValue;

            Length.DimensionNominalValue = EnsurePositive(length.DimensionNominalValue, nameof(length));
            Length.DimensionNominalValue = length.DimensionNominalValue;

            WallThickness.DimensionNominalValue = EnsureNonNegative(wallThickness.DimensionNominalValue, nameof(wallThickness));
            WallThickness.DimensionNominalValue = wallThickness.DimensionNominalValue;
        }

        public void ConfigureOval(CAD_Dimension majorAxis, CAD_Dimension minorAxis, CAD_Dimension length, CAD_Dimension wallThickness )
        {
            CrossSectionType = CrossSectionTypeEnum.Oval;

            MajorAxis.DimensionNominalValue = EnsurePositive(majorAxis.DimensionNominalValue, nameof(majorAxis));
            Width.DimensionNominalValue = MajorAxis.DimensionNominalValue;

            MinorAxis.DimensionNominalValue = EnsurePositive(minorAxis.DimensionNominalValue, nameof(minorAxis));
            Height.DimensionNominalValue = MinorAxis.DimensionNominalValue;

            Length.DimensionNominalValue = EnsurePositive(length.DimensionNominalValue, nameof(length));
            Length.DimensionNominalValue = length.DimensionNominalValue;

            WallThickness.DimensionNominalValue = EnsureNonNegative(wallThickness.DimensionNominalValue, nameof(wallThickness));
            WallThickness.DimensionNominalValue = wallThickness.DimensionNominalValue;
        }

        public void SetMaxPressure(Double pressure) => MaxPressure = EnsureNonNegative(pressure, nameof(pressure));

        public Double CrossSectionArea => CrossSectionType switch
        {
            CrossSectionTypeEnum.Circular => CircleArea(Width.DimensionNominalValue * 0.5 - WallThickness.DimensionNominalValue),
            CrossSectionTypeEnum.Square => Math.Pow(Math.Max(Width.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue, 0), 2),
            CrossSectionTypeEnum.Rectangular => Math.Max(Width.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue, 0) * Math.Max(Height.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue, 0),
            CrossSectionTypeEnum.Oval => Math.PI * Math.Max((Width.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue) * 0.5, 0) * Math.Max((Height.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue) * 0.5, 0),
            _ => Math.Max(Width.DimensionNominalValue, 0) * Math.Max(Height.DimensionNominalValue, 0)
        };

        public Double HydraulicDiameter
        {
            get
            {
                return CrossSectionType switch
                {
                    CrossSectionTypeEnum.Circular => Math.Max(Diameter.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue, 0),
                    CrossSectionTypeEnum.Square or CrossSectionTypeEnum.Rectangular => CalculateHydraulicDiameter(Math.Max(Width.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue  , 0), Math.Max(Height.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue, 0)),
                    CrossSectionTypeEnum.Oval => 4 * CrossSectionArea / OvalPerimeter(),
                    _ => 0
                };
            }
        }

        public Double SurfaceArea => 2 * (Width.DimensionNominalValue * Length.DimensionNominalValue + Height.DimensionNominalValue * Length.DimensionNominalValue + Width.DimensionNominalValue * Height.DimensionNominalValue);

        public Double CalculateVolume() => CrossSectionArea * Length.DimensionNominalValue;

        public Double EstimateAirVelocity(Double volumetricFlow)
        {
            var flow = EnsureNonNegative(volumetricFlow, nameof(volumetricFlow));
            var area = CrossSectionArea;
            return area <= 0 ? 0 : flow / area;
        }

        public Double EstimatePressureDrop(Double frictionFactor, Double airDensity, Double velocity)
        {
            var f = EnsureNonNegative(frictionFactor, nameof(frictionFactor));
            var density = EnsureNonNegative(airDensity, nameof(airDensity));
            var v = EnsureNonNegative(velocity, nameof(velocity));
            if (HydraulicDiameter <= 0)
            {
                return 0;
            }

            return f * (Length.DimensionNominalValue / HydraulicDiameter) * 0.5 * density * v * v;
        }

        public Boolean SupportsPressure(Double pressure)
        {
            EnsureNonNegative(pressure, nameof(pressure));
            return MaxPressure <= 0 || pressure <= MaxPressure;
        }

        public override String ToString() => $"{CrossSectionType} duct {Width:0.###}x{Height:0.###}x{Length:0.###}";

        private static Double EnsurePositive(Double value, String parameterName)
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Value must be positive.");
            }

            return value;
        }

        private static Double EnsureNonNegative(Double value, String parameterName)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Value cannot be negative.");
            }

            return value;
        }

        private static Double CircleArea(Double radius)
        {
            if (radius <= 0)
            {
                return 0;
            }

            return Math.PI * radius * radius;
        }

        private static Double CalculateHydraulicDiameter(Double width, Double height)
        {
            if (width <= 0 || height <= 0)
            {
                return 0;
            }

            return 2 * width * height / (width + height);
        }

        private Double OvalPerimeter()
        {
            if (Width.DimensionNominalValue <= 0 || Height.DimensionNominalValue <= 0)
            {
                return 0;
            }

            var a = Math.Max((Width.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue) * 0.5, 0);
            var b = Math.Max((Height.DimensionNominalValue - 2 * WallThickness.DimensionNominalValue) * 0.5, 0);
            var h = Math.Pow(a - b, 2) / Math.Pow(a + b, 2);
            return Math.PI * (a + b) * (1 + (3 * h) / (10 + Math.Sqrt(4 - 3 * h)));
        }
        #endregion
        //  *****************************************************************************************
    }
}
