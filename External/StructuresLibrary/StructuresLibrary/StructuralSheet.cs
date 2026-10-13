using System;
using CAD;

namespace Structures
{
    public class StructuralSheet : StructuralElement
    {
        public StructuralSheet()
        {
        }

        public StructuralSheet(CAD_Dimension length, CAD_Dimension width, CAD_Dimension thickness)
        {
            Length = length ?? throw new ArgumentNullException(nameof(length));
            Width = width ?? throw new ArgumentNullException(nameof(width));
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
        }

        public CAD_Dimension Length { get; set; }

        public CAD_Dimension Width { get; set; }

        public CAD_Dimension Thickness { get; set; }
    }
}