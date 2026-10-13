using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class StructuralElement : SE_Component
    {
        public StructuralElement()
        {
        }

        public StructuralElement(Material material, CAD_Parameter weight)
        {
            MyMaterial = material ?? throw new ArgumentNullException(nameof(material));
            Weight = weight ?? throw new ArgumentNullException(nameof(weight));
        }

        public Material MyMaterial { get; set; }

        public CAD_Parameter Weight { get; set; }

        public CAD_Hole CurrentHole { get; private set; }

        public StructuralLoad CurrentLoad { get; private set; }

        public List<CAD_Hole> Holes { get; } = new();

        public List<StructuralLoad> MyLoads { get; } = new();

        public void SetCurrentHole(CAD_Hole hole)
        {
            CurrentHole = hole ?? throw new ArgumentNullException(nameof(hole));

            if (!Holes.Contains(hole))
            {
                Holes.Add(hole);
            }
        }

        public void SetCurrentLoad(StructuralLoad load)
        {
            CurrentLoad = load ?? throw new ArgumentNullException(nameof(load));
            if (!MyLoads.Contains(load))
            {
                MyLoads.Add(load);
            }
        }

        public void AddHole(CAD_Hole hole)
        {
            if (hole == null)
            {
                throw new ArgumentNullException(nameof(hole));
            }

            Holes.Add(hole);
            CurrentHole = hole;
        }

        public bool RemoveHole(CAD_Hole hole)
        {
            if (hole == null)
            {
                return false;
            }

            var removed = Holes.Remove(hole);
            if (removed && ReferenceEquals(CurrentHole, hole))
            {
                CurrentHole = Holes.Count > 0 ? Holes[^1] : null;
            }

            return removed;
        }

        public void ClearHoles()
        {
            if (Holes.Count == 0)
            {
                return;
            }

            Holes.Clear();
            CurrentHole = null;
        }

        public void AddLoad(StructuralLoad load)
        {
            if (load == null)
            {
                throw new ArgumentNullException(nameof(load));
            }

            MyLoads.Add(load);
            CurrentLoad = load;
        }

        public bool RemoveLoad(StructuralLoad load)
        {
            if (load == null)
            {
                return false;
            }

            var removed = MyLoads.Remove(load);
            if (removed && ReferenceEquals(CurrentLoad, load))
            {
                CurrentLoad = MyLoads.Count > 0 ? MyLoads[^1] : null;
            }

            return removed;
        }

        public void ClearLoads()
        {
            if (MyLoads.Count == 0)
            {
                return;
            }

            MyLoads.Clear();
            CurrentLoad = null;
        }
    }
}
