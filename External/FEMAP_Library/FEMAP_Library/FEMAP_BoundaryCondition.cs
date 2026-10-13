using System;
using System.Collections.Generic;
using Mathematics;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_BOUNDARYCONDITION
    //
    //  Common base for constraints and loads.  A boundary condition is applied either to nodes
    //  and elements directly, or to geometry (surfaces / solids) that FEMAP expands onto the mesh.
    //  ************************************************************
    public abstract class FEMAP_BoundaryCondition : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  FEMAP_BOUNDARYCONDITION CONSTRUCTOR
        //
        //  ************************************************************
        #region
        protected FEMAP_BoundaryCondition() { }

        protected FEMAP_BoundaryCondition(int femapId, string? name) : base(femapId, name) { }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  BC Definition
        public string? MyDefinition { get; set; }
        //
        //  BC Equation (for spatially varying boundary conditions)
        public Equation? MyEquation { get; set; }
        //
        //  Coordinate system the BC components are expressed in (null = Basic Rectangular)
        public FEMAP_CoordinateSystem? MyCoordinateSystem { get; set; }
        //
        //  BC Geometry
        public ThreeDGeometry? MyGeometry { get; set; }
        public List<FEMAP_Surface> MySurfaces { get; set; } = new();
        //
        //  BC Nodes
        public FEMAP_Node? CurrentNode { get; set; }
        public List<FEMAP_Node> MyNodes { get; set; } = new();
        //
        //  BC Elements (face loads such as pressure and heat flux)
        public List<FEMAP_Element> MyElements { get; set; } = new();
        //
        //  True when applied to geometry rather than directly to nodes or elements
        public bool IsGeometryBased => MySurfaces.Count > 0 || MyGeometry is not null;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public void ApplyTo(FEMAP_Node node)
        {
            ArgumentNullException.ThrowIfNull(node);
            if (!MyNodes.Contains(node)) MyNodes.Add(node);
            CurrentNode = node;
        }

        public void ApplyTo(IEnumerable<FEMAP_Node> nodes)
        {
            foreach (var node in nodes) ApplyTo(node);
        }

        public void ApplyTo(FEMAP_Element element)
        {
            ArgumentNullException.ThrowIfNull(element);
            if (!MyElements.Contains(element)) MyElements.Add(element);
        }

        public void ApplyTo(IEnumerable<FEMAP_Element> elements)
        {
            foreach (var element in elements) ApplyTo(element);
        }

        public void ApplyTo(FEMAP_Surface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            if (!MySurfaces.Contains(surface)) MySurfaces.Add(surface);
        }
        #endregion
        //  *****************************************************************************************
    }
}
