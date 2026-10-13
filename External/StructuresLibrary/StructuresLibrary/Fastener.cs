using CAD;
using SE_Library;

namespace Structures
{
    public class Fastener : StructuralElement
    {
        public enum FastenerTypeEnum
        {
            Bolt = 0,
            Washer,
            Nut,
            Screw,
            Rivet,
            Ring,
            Key,
            Pin,
            Spline,
            RetainingRing
        }

        public FastenerTypeEnum FastenerType { get; set; }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? NominalDiameter { get; set; }

        public CAD_Dimension? Taper { get; set; }

        public bool HasExtThread { get; set; }

        public CAD.Thread? MyThread { get; set; }
    }
}
