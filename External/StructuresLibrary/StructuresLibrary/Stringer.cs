using System;
using System.Collections.Generic;
using CAD;

namespace Structures
{
    public class Stringer : StructuralElement
    {
        public enum StringerProfileType
        {
            Hat,
            Z,
            T,
            L,
            Omega,
            Blade
        }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? WebHeight { get; set; }

        public CAD_Dimension? FlangeWidth { get; set; }

        public CAD_Dimension? Pitch { get; set; }

        public CAD_Dimension? FastenerPitch { get; set; }

        public CAD_Dimension? EdgeDistance { get; set; }

        public StringerProfileType ProfileType { get; set; } = StringerProfileType.Z;

        public bool IsIntegral { get; set; }

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public Stringer()
        {
        }

        public double ComputeVolume()
        {
            var thickness = RequireDimension(Thickness, nameof(Thickness));
            var length = RequireDimension(Length, nameof(Length));
            var width = RequireDimension(Width, nameof(Width));

            return thickness * length * width;
        }

        public double ComputeCrossSectionArea()
        {
            var thickness = RequireDimension(Thickness, nameof(Thickness));
            var width = RequireDimension(Width, nameof(Width));

            var area = thickness * width;
            var webHeight = GetOptionalValue(WebHeight);
            var flangeWidth = GetOptionalValue(FlangeWidth);

            // Add web and flange contributions (simplified rectangular assumption)
            area += thickness * webHeight;
            area += thickness * flangeWidth;

            return area;
        }

        public double ComputeMomentOfInertiaAboutSkin()
        {
            var thickness = RequireDimension(Thickness, nameof(Thickness));
            var width = RequireDimension(Width, nameof(Width));
            var webHeight = GetOptionalValue(WebHeight);

            var baseInertia = (thickness * Math.Pow(width, 3)) / 12.0;
            var webInertia = webHeight <= 0
                ? 0
                : (width * Math.Pow(webHeight, 3)) / 12.0;

            var centroidOffset = webHeight / 2.0;
            return baseInertia + webInertia + (thickness * width) * Math.Pow(centroidOffset, 2);
        }

        public double ComputeLinearMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Density must be positive.");
            }

            var area = ComputeCrossSectionArea();
            return area * materialDensity;
        }

        public double EstimateCriticalBucklingLoad(double modulusOfElasticity)
        {
            if (modulusOfElasticity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(modulusOfElasticity), "Modulus must be positive.");
            }

            var inertia = ComputeMomentOfInertiaAboutSkin();
            var length = RequireDimension(Length, nameof(Length));

            return Math.PI * Math.PI * modulusOfElasticity * inertia / Math.Pow(length, 2);
        }

        public void AttachFastener(Fastener fastener)
        {
            if (fastener == null)
            {
                throw new ArgumentNullException(nameof(fastener));
            }

            Fasteners.Add(fastener);
        }

        public bool DetachFastener(Fastener fastener)
        {
            if (fastener == null)
            {
                return false;
            }

            return Fasteners.Remove(fastener);
        }

        public void ClearFasteners()
        {
            if (Fasteners.Count == 0)
            {
                return;
            }

            Fasteners.Clear();
        }

        private static double RequireDimension(CAD_Dimension? dimension, string propertyName)
        {
            if (dimension == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this calculation.");
            }

            return dimension.DimensionNominalValue;
        }

        private static double GetOptionalValue(CAD_Dimension? dimension)
        {
            return dimension?.DimensionNominalValue ?? 0d;
        }
    }
}
