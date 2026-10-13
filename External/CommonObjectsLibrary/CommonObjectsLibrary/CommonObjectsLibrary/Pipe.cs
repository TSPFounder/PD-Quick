using System;
using CAD;
using Mathematics;
using SE_Library;

namespace CommonObjects
{
    public class Pipe 
    {
        public enum CrossSectionalGeometryTypeEnum
        {
            Circular = 0,
            Square,
            Rectangular,
            Elliptical,
            Other
        }

        

        public CrossSectionalGeometryTypeEnum CrossSectionType { get; private set; } = CrossSectionalGeometryTypeEnum.Circular;

        public CAD_Dimension Length { get; private set; }

        public CAD_Dimension Thickness { get; private set; }

        public CAD_Dimension OuterRadius { get; private set; }

        public CAD_Dimension InnerRadius { get; private set; }

        public CAD_Dimension Width { get; private set; }

        public CAD_Dimension Height { get; private set; }

        public CAD_Dimension MajorRadius { get; private set; }

        public CAD_Dimension MinorRadius { get; private set; }

        public Boolean HasThread { get; private set; }

        public CAD_Dimension ThreadPitch { get; private set; }

        public CAD_Parameter Volume { get; private set; }
        public CAD_ParameterValue VolumeValue { get; private set; }

        public CAD_Parameter InternalVolume { get; private set; }
        public CAD_ParameterValue InternalVolumeValue{ get; private set; }

        public Pipe()
        {
            Length = new CAD_Dimension();
            Thickness = new CAD_Dimension();
            OuterRadius = new CAD_Dimension();
            InnerRadius = new CAD_Dimension();
            Width = new CAD_Dimension();
            Height = new CAD_Dimension();
            MajorRadius = new CAD_Dimension();
            MinorRadius = new CAD_Dimension();
            ThreadPitch = new CAD_Dimension();

            VolumeValue = new CAD_ParameterValue(CAD_Parameter.ParameterType.Double);
            Volume.Value = VolumeValue;

            InternalVolumeValue = new CAD_ParameterValue(CAD_Parameter.ParameterType.Double);
            InternalVolume.Value = InternalVolumeValue;


        }

        public void ConfigureCircular(CAD_Dimension outerDiameter, CAD_Dimension thickness, CAD_Dimension length)
        {
            CrossSectionType = CrossSectionalGeometryTypeEnum.Circular;

            OuterRadius.DimensionNominalValue = EnsurePositive(outerDiameter.DimensionNominalValue * 0.5, nameof(outerDiameter));


            Thickness.DimensionNominalValue = EnsureNonNegative(thickness.DimensionNominalValue, nameof(thickness));


            InnerRadius.DimensionNominalValue = Math.Max(OuterRadius.DimensionNominalValue - Thickness.DimensionNominalValue, 0);


            Length.DimensionNominalValue = EnsurePositive(length.DimensionNominalValue, nameof(length.DimensionNominalValue));


            Width = Height = MajorRadius = MinorRadius;
        }

        public void ConfigureRectangular(CAD_Dimension width, CAD_Dimension height, CAD_Dimension thickness, CAD_Dimension length)
        {
            CrossSectionType = CrossSectionalGeometryTypeEnum.Rectangular;

            Width.DimensionNominalValue = EnsurePositive(width.DimensionNominalValue, nameof(width));
            Height.DimensionNominalValue = EnsurePositive(height.DimensionNominalValue, nameof(height));
            Thickness.DimensionNominalValue = EnsureNonNegative(thickness.DimensionNominalValue, nameof(thickness));
            Length.DimensionNominalValue = EnsurePositive(length.DimensionNominalValue, nameof(length));
            OuterRadius.DimensionNominalValue = MajorRadius.DimensionNominalValue = Width.DimensionNominalValue * 0.5;
            MinorRadius.DimensionNominalValue = Height.DimensionNominalValue * 0.5;
            InnerRadius.DimensionNominalValue = 0;
        }

        public void ConfigureElliptical(CAD_Dimension majorDiameter, CAD_Dimension minorDiameter, CAD_Dimension thickness, Double length)
        {
            CrossSectionType = CrossSectionalGeometryTypeEnum.Elliptical;

            MajorRadius.DimensionNominalValue = EnsurePositive(majorDiameter.DimensionNominalValue * 0.5, nameof(majorDiameter));
            MinorRadius.DimensionNominalValue = EnsurePositive(minorDiameter.DimensionNominalValue * 0.5, nameof(minorDiameter));
            Thickness.DimensionNominalValue = EnsureNonNegative(thickness.DimensionNominalValue, nameof(thickness));
            Length.DimensionNominalValue = EnsurePositive(length, nameof(length));
            OuterRadius.DimensionNominalValue = 0;
            InnerRadius.DimensionNominalValue = 0;
            Width.DimensionNominalValue = Height.DimensionNominalValue = 0;
        }

        public void EnableThread(CAD_Dimension pitch)
        {
            HasThread = true;
            ThreadPitch.DimensionNominalValue = EnsurePositive(pitch.DimensionNominalValue , nameof(pitch));
        }

        public void DisableThread()
        {
            HasThread = false;
            ThreadPitch.DimensionNominalValue  = 0;
        }

        public Double FlowArea => CrossSectionType switch
        {
            CrossSectionalGeometryTypeEnum.Circular => CircleArea(InnerRadius.DimensionNominalValue),
            CrossSectionalGeometryTypeEnum.Square or CrossSectionalGeometryTypeEnum.Rectangular => Math.Max(Width.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0) * Math.Max(Height.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0),
            CrossSectionalGeometryTypeEnum.Elliptical => Math.PI * Math.Max(MajorRadius.DimensionNominalValue - Thickness.DimensionNominalValue, 0) * Math.Max(MinorRadius.DimensionNominalValue - Thickness.DimensionNominalValue, 0),
            _ => 0
        };

        public Double CrossSectionArea => CrossSectionType switch
        {
            CrossSectionalGeometryTypeEnum.Circular => CircleArea(OuterRadius.DimensionNominalValue) - CircleArea(InnerRadius.DimensionNominalValue),
            CrossSectionalGeometryTypeEnum.Square or CrossSectionalGeometryTypeEnum.Rectangular => Width.DimensionNominalValue * Height.DimensionNominalValue - Math.Max(Width.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0) * Math.Max(Height.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0),
            CrossSectionalGeometryTypeEnum.Elliptical => Math.PI * MajorRadius.DimensionNominalValue * MinorRadius.DimensionNominalValue - Math.PI * Math.Max(MajorRadius.DimensionNominalValue - Thickness.DimensionNominalValue, 0) * Math.Max(MinorRadius.DimensionNominalValue - Thickness.DimensionNominalValue, 0),
            _ => 0
        };

        public void SetInternalVolumeValue(Double FlowArea)
        {
            InternalVolumeValue.Set(FlowArea * Length.DimensionNominalValue);
        }
        
        
       

        public Double EstimateWeight(Double density)
        {
            var validDensity = EnsureNonNegative(density, nameof(density));
            return VolumeValue.TryGetDouble(out var volume) ? volume * validDensity : 0;
        }

        public Double EstimateFluidMass(Double fluidDensity, Double internalVolumeValue)
        {
            Double validDensity = EnsureNonNegative(fluidDensity, nameof(fluidDensity));

            return internalVolumeValue * validDensity;
        }

        public Double SectionModulus => CrossSectionType switch
        {
            CrossSectionalGeometryTypeEnum.Circular => CircleSectionModulus(OuterRadius.DimensionNominalValue, InnerRadius.DimensionNominalValue),
            CrossSectionalGeometryTypeEnum.Rectangular or CrossSectionalGeometryTypeEnum.Square => RectangularSectionModulus(Width.DimensionNominalValue, Height.DimensionNominalValue, Thickness.DimensionNominalValue),
            _ => 0
        };

        public Double MomentOfInertia => CrossSectionType switch
        {
            CrossSectionalGeometryTypeEnum.Circular => Math.PI / 4 * (Math.Pow(OuterRadius.DimensionNominalValue, 4) - Math.Pow(InnerRadius.DimensionNominalValue, 4)),
            CrossSectionalGeometryTypeEnum.Rectangular or CrossSectionalGeometryTypeEnum.Square => (Width.DimensionNominalValue * Math.Pow(Height.DimensionNominalValue, 3) - Math.Max(Width.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0) * Math.Pow(Math.Max(Height.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0), 3)) / 12,
            _ => 0
        };

        public Double CalculatePressureDrop(Double frictionFactor, Double fluidDensity, Double velocity)
        {
            var f = EnsureNonNegative(frictionFactor, nameof(frictionFactor));
            var density = EnsureNonNegative(fluidDensity, nameof(fluidDensity));
            var v = EnsureNonNegative(velocity, nameof(velocity));
            if (FlowArea <= 0)
            {
                return 0;
            }

            var hydraulicDiameter = 4 * FlowArea / WettedPerimeter();
            if (hydraulicDiameter <= 0)
            {
                return 0;
            }

            return f * (Length.DimensionNominalValue / hydraulicDiameter) * 0.5 * density * v * v;
        }

        public override String ToString() => $"{CrossSectionType} pipe L={Length:0.###}";

        private static Double CircleArea(Double radius)
        {
            if (radius <= 0)
            {
                return 0;
            }

            return Math.PI * radius * radius;
        }

        private static Double CircleSectionModulus(Double outerRadius, Double innerRadius)
        {
            if (outerRadius <= 0)
            {
                return 0;
            }

            return (Math.PI * (Math.Pow(outerRadius, 4) - Math.Pow(innerRadius, 4))) / (4 * outerRadius);
        }

        private static Double RectangularSectionModulus(Double width, Double height, Double thickness)
        {
            if (width <= 0 || height <= 0)
            {
                return 0;
            }

            var outer = width * Math.Pow(height, 2) / 6;
            var innerWidth = Math.Max(width - 2 * thickness, 0);
            var innerHeight = Math.Max(height - 2 * thickness, 0);
            var inner = innerWidth * Math.Pow(innerHeight, 2) / 6;
            return outer - inner;
        }

        private Double WettedPerimeter()
        {
            return CrossSectionType switch
            {
                CrossSectionalGeometryTypeEnum.Circular => 2 * Math.PI * InnerRadius.DimensionNominalValue,
                CrossSectionalGeometryTypeEnum.Rectangular or CrossSectionalGeometryTypeEnum.Square => 2 * (Math.Max(Width.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0) + Math.Max(Height.DimensionNominalValue - 2 * Thickness.DimensionNominalValue, 0)),
                CrossSectionalGeometryTypeEnum.Elliptical => 2 * Math.PI * Math.Sqrt(0.5 * (Math.Pow(Math.Max(MajorRadius.DimensionNominalValue - Thickness.DimensionNominalValue, 0), 2) + Math.Pow(Math.Max(MinorRadius.DimensionNominalValue - Thickness.DimensionNominalValue, 0), 2))),
                _ => 0
            };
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
    }
}
