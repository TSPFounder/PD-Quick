using System;
using CAD;

namespace Structures
{
    public class Rectangular_Beam : Beam
    {
        public Rectangular_Beam()
        {
        }

        public Rectangular_Beam(CAD_Dimension width, CAD_Dimension height)
        {
            Width = width ?? throw new ArgumentNullException(nameof(width));
            Height = height ?? throw new ArgumentNullException(nameof(height));
        }

        public CAD_Dimension Width { get; set; }

        public CAD_Dimension Height { get; set; }
    }
}