using System;
using CAD;

namespace Structures
{
    public class Triangular_Beam : Beam
    {
        public Triangular_Beam()
        {
        }

        public Triangular_Beam(CAD_Dimension baseDimension, CAD_Dimension heightDimension)
        {
            Base = baseDimension ?? throw new ArgumentNullException(nameof(baseDimension));
            Height = heightDimension ?? throw new ArgumentNullException(nameof(heightDimension));
        }

        public CAD_Dimension Base { get; set; }

        public CAD_Dimension Height { get; set; }
    }
}