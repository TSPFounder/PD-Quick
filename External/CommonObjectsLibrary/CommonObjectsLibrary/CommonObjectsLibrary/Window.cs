using System;
using CAD;
using Mathematics;
using SE_Library;

namespace CommonObjects
{
    public class Window
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        public CAD_Dimension Length { get; } = new CAD_Dimension();

        public CAD_Dimension Width { get; } = new CAD_Dimension();

        public CAD_Dimension Thickness { get; } = new CAD_Dimension();

        public CAD_Parameter Weight { get; } = new CAD_Parameter();

        public CAD_Parameter Area { get; } = new CAD_Parameter();

        public CAD_Parameter Perimeter { get; } = new CAD_Parameter();

        public CAD_Parameter Volume { get; } = new CAD_Parameter();

        public CAD_Parameter AspectRatio { get; } = new CAD_Parameter();

        public CAD_ParameterValue WeightValue;
        public CAD_ParameterValue AreaValue;
        public CAD_ParameterValue PerimeterValue;
        public CAD_ParameterValue VolumeValue;
        public CAD_ParameterValue AspectRatioValue;

        public Boolean IsSquare => Math.Abs(Length.DimensionNominalValue - Width.DimensionNominalValue) < 1e-6;
        //  *****************************************************************************************


        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************
        public Window(CAD_Dimension length, CAD_Dimension width, CAD_Dimension thickness, CAD_Parameter weight)
        {
            Length = length;
            Width = width;
            Thickness = thickness;
            Weight = weight;

         WeightValue = new CAD_ParameterValue(CAD_Parameter.ParameterType.Double);
         WeightValue.Set(2.0);
         Weight.Value = WeightValue;

         AreaValue = new CAD_ParameterValue(CAD_Parameter.ParameterType.Double);
        Area.Value = AreaValue;
        AreaValue.Set(Length.DimensionNominalValue * Width.DimensionNominalValue);

         PerimeterValue = new CAD_ParameterValue(CAD_Parameter.ParameterType.Double);
         Perimeter.Value = PerimeterValue;
         PerimeterValue.Set(2 * (Length.DimensionNominalValue + Width.DimensionNominalValue));

         VolumeValue = new CAD_ParameterValue(CAD_Parameter.ParameterType.Double);
         Volume.Value = VolumeValue;
         VolumeValue.Set(Length.DimensionNominalValue * Width.DimensionNominalValue * Thickness.DimensionNominalValue);

         AspectRatioValue = new CAD_ParameterValue(CAD_Parameter.ParameterType.Double);
         AspectRatio.Value = AspectRatioValue;
         AspectRatioValue.Set(Width.DimensionNominalValue / Length.DimensionNominalValue);

         //UpdateDerivedParameters();
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public Double Height
        {
            get => Thickness.DimensionNominalValue;
            set
            {
                Thickness.DimensionNominalValue = EnsureNonNegative(value, nameof(Height));
                //UpdateDerivedParameters();
            }
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        public void ConfigureDimensions(Double length, Double width, Double thickness)
        {
            Length.DimensionNominalValue = EnsurePositive(length, nameof(length));
            Width.DimensionNominalValue = EnsurePositive(width, nameof(width));
            Thickness.DimensionNominalValue = EnsureNonNegative(thickness, nameof(thickness));
            //UpdateDerivedParameters();
        }
        /*
        public void SetWeight(Double weight)
        {
            AssignEquationValue(Weight, nameof(Weight), EnsureNonNegative(weight, nameof(weight)));
        }
        */

        public Double EstimateWindLoad(Double windPressure)
        {
            var pressure = EnsureNonNegative(windPressure, nameof(windPressure));
            return AreaValue.TryGetDouble(out var area) ? area * pressure : 0;
        }

        public Double EstimateSupportReaction(Double numberOfSupports)
        {
            var supports = EnsurePositive(numberOfSupports, nameof(numberOfSupports));
            return supports <= 0 ? 0 : WeightValue.TryGetDouble(out var weight) ? weight / supports : 0;
        }

        public Double RequiredGlassStrength(Double safetyFactor, Double allowableStress)
        {
            var factor = EnsurePositive(safetyFactor, nameof(safetyFactor));
            var stress = EnsurePositive(allowableStress, nameof(allowableStress));
            var load = EstimateWindLoad(stress);
            return load * factor;
        }

        public override String ToString()
        {
            return $"Window {Length.DimensionNominalValue:0.###} x {Width.DimensionNominalValue:0.###}";
        }

        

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
        //  *****************************************************************************************
    }
}