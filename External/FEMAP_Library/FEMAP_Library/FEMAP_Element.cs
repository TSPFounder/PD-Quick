using System;
using System.Collections.Generic;
using System.Linq;
using Mathematics;

namespace FEMAP_Library
{
    public class FEMAP_Element : MeshElement, IFEMAP_Entity
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private int _FEMAP_ID;
        private TopologyEnum _Topology = TopologyEnum.Other;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        //
        //  Element Family: what the element represents physically (FEMAP "Element Type")
        public enum ElementFamilyEnum
        {
            Rod = 0,
            Bar,
            Tube,
            Link,
            Beam,
            Spring,
            DOFSpring,
            CurvedBeam,
            Gap,
            PlotOnly,
            Shear,
            Membrane,
            Bending,
            Plate,
            PlaneStrain,
            Laminate,
            Axisymmetric,
            Solid,
            Mass,
            MassMatrix,
            StiffnessMatrix,
            Rigid,
            Weld,
            Other
        }
        //
        //  Topology: node count and arrangement (FEMAP "Element Shape")
        public enum TopologyEnum
        {
            Point = 0,
            Line2,
            Line3,
            Tri3,
            Tri6,
            Quad4,
            Quad8,
            Tetra4,
            Tetra10,
            Wedge6,
            Wedge15,
            Brick8,
            Brick20,
            Pyramid5,
            Pyramid13,
            Other
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_ELEMENT CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Element() { }

        public FEMAP_Element(int femapId, ElementFamilyEnum family, TopologyEnum topology,
                             FEMAP_Property? property = null)
        {
            FEMAP_ID = femapId;
            Family = family;
            Topology = topology;
            Property = property;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Identification (mirrored into MeshElement.ID so Mathematics code sees the same ID)
        public int FEMAP_ID
        {
            get => _FEMAP_ID;
            set
            {
                _FEMAP_ID = value;
                ID = value.ToString();
            }
        }
        public FEMAP_Entity.FEMAP_EntityTypeEnum EntityType => FEMAP_Entity.FEMAP_EntityTypeEnum.Element;
        //
        //  Type
        public ElementFamilyEnum Family { get; set; } = ElementFamilyEnum.Other;
        //
        //  Setting the topology keeps MeshElement.ElementType and Order in step
        public TopologyEnum Topology
        {
            get => _Topology;
            set
            {
                _Topology = value;
                (ElementType, Order) = ToMeshElementType(value);
            }
        }
        //
        //  Owned & Owning Objects
        //
        //  Property (and through it, Material)
        public FEMAP_Property? Property { get; set; }
        public FEMAP_Material? Material => Property?.Material;
        //
        //  Orientation vector for line elements (beam / bar v-vector)
        public Vector? Orientation { get; set; }
        //
        //  FEMAP nodes in connectivity order
        public IEnumerable<FEMAP_Node> FEMAP_Nodes => Nodes.OfType<FEMAP_Node>();
        public bool IsComplete => Nodes.Count == RequiredNodeCount(Topology);
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Connect nodes in order, and register this element on each node
        public void Connect(IEnumerable<FEMAP_Node> nodes)
        {
            foreach (var node in nodes)
            {
                AddNode(node);
                node.AttachElement(this);
            }
        }

        public static int RequiredNodeCount(TopologyEnum topology) => topology switch
        {
            TopologyEnum.Point => 1,
            TopologyEnum.Line2 => 2,
            TopologyEnum.Line3 => 3,
            TopologyEnum.Tri3 => 3,
            TopologyEnum.Tri6 => 6,
            TopologyEnum.Quad4 => 4,
            TopologyEnum.Quad8 => 8,
            TopologyEnum.Tetra4 => 4,
            TopologyEnum.Tetra10 => 10,
            TopologyEnum.Wedge6 => 6,
            TopologyEnum.Wedge15 => 15,
            TopologyEnum.Brick8 => 8,
            TopologyEnum.Brick20 => 20,
            TopologyEnum.Pyramid5 => 5,
            TopologyEnum.Pyramid13 => 13,
            _ => -1
        };

        private static (ElementTypeEnum, OrderEnum) ToMeshElementType(TopologyEnum topology) => topology switch
        {
            TopologyEnum.Tri3 => (ElementTypeEnum.Triangle, OrderEnum.First),
            TopologyEnum.Tri6 => (ElementTypeEnum.Triangle, OrderEnum.Second),
            TopologyEnum.Quad4 => (ElementTypeEnum.Quadrilateral, OrderEnum.First),
            TopologyEnum.Quad8 => (ElementTypeEnum.Quadrilateral, OrderEnum.Second),
            TopologyEnum.Tetra4 => (ElementTypeEnum.Tetrahedron, OrderEnum.First),
            TopologyEnum.Tetra10 => (ElementTypeEnum.Tetrahedron, OrderEnum.Second),
            TopologyEnum.Brick8 => (ElementTypeEnum.Hexahedron, OrderEnum.First),
            TopologyEnum.Brick20 => (ElementTypeEnum.Hexahedron, OrderEnum.Second),
            TopologyEnum.Line3 or TopologyEnum.Wedge15 or TopologyEnum.Pyramid13 => (ElementTypeEnum.Other, OrderEnum.Second),
            _ => (ElementTypeEnum.Other, OrderEnum.First)
        };

        public override string ToString() => $"Element {FEMAP_ID} ({Family}, {Topology})";
        #endregion
        //  *****************************************************************************************
    }
}
