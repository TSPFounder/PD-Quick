using System;
using CAD;

namespace Structures
{
    public class Circular_Beam : Beam
    {
        private CAD_Dimension _radius;
        private CAD_Dimension _diameter;

        public Circular_Beam()
        {
            _radius = new CAD_Dimension();
            _diameter = new CAD_Dimension();
        }

        public Circular_Beam(CAD_Dimension radius, CAD_Dimension diameter)
        {
            _radius = radius ?? throw new ArgumentNullException(nameof(radius));
            _diameter = diameter ?? throw new ArgumentNullException(nameof(diameter));
        }

        public CAD_Dimension Radius
        {
            get => _radius;
            set
            {
                _radius = value ?? throw new ArgumentNullException(nameof(value));
                _diameter ??= new CAD_Dimension();
                _diameter.DimensionNominalValue = _radius.DimensionNominalValue * 2;
            }
        }

        public CAD_Dimension Diameter
        {
            get => _diameter;
            set
            {
                _diameter = value ?? throw new ArgumentNullException(nameof(value));
                _radius ??= new CAD_Dimension();
                _radius.DimensionNominalValue = _diameter.DimensionNominalValue / 2;
            }
        }
    }
}