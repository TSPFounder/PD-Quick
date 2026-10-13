using System;
using System.Collections.Generic;
using System.Linq;
using Mathematics;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_MESH
    //
    //  The model's node and element container, plus the default mesh sizing FEMAP applies to
    //  geometry that has no mesh attributes of its own.
    //  ************************************************************
    public class FEMAP_Mesh : Mesh
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private readonly Dictionary<int, FEMAP_Node> _NodeIndex = new();
        private readonly Dictionary<int, FEMAP_Element> _ElementIndex = new();
        private int _MaxNodeID;
        private int _MaxElementID;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_MESH CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Mesh() { }

        public FEMAP_Mesh(string? name) : base(null, name) { }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Mesh Control
        public double? DefaultElementSize { get; set; }
        public int MinElementsOnEdge { get; set; } = 1;
        public bool MidsideNodes { get; set; }
        //
        //  FEMAP views of the base node and element lists
        public IEnumerable<FEMAP_Node> FEMAP_Nodes => Nodes.OfType<FEMAP_Node>();
        public IEnumerable<FEMAP_Element> FEMAP_Elements => Elements.OfType<FEMAP_Element>();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Nodes and elements are indexed by FEMAP ID so lookups and numbering stay fast on
        //  large meshes.  Add and remove FEMAP entities through these methods, not the base
        //  Mesh ones, so the index stays in step.
        public int NextNodeID() => _MaxNodeID + 1;
        public int NextElementID() => _MaxElementID + 1;

        public FEMAP_Node? FindNode(int femapId) => _NodeIndex.GetValueOrDefault(femapId);
        public FEMAP_Element? FindElement(int femapId) => _ElementIndex.GetValueOrDefault(femapId);

        public FEMAP_Node AddNode(FEMAP_Node node)
        {
            ArgumentNullException.ThrowIfNull(node);
            if (node.FEMAP_ID <= 0)
                node.FEMAP_ID = NextNodeID();
            else if (_NodeIndex.ContainsKey(node.FEMAP_ID))
                throw new InvalidOperationException($"Node {node.FEMAP_ID} already exists.");

            base.AddNode(node);
            _NodeIndex[node.FEMAP_ID] = node;
            _MaxNodeID = Math.Max(_MaxNodeID, node.FEMAP_ID);
            return node;
        }

        public FEMAP_Element AddElement(FEMAP_Element element)
        {
            ArgumentNullException.ThrowIfNull(element);
            if (element.FEMAP_ID <= 0)
                element.FEMAP_ID = NextElementID();
            else if (_ElementIndex.ContainsKey(element.FEMAP_ID))
                throw new InvalidOperationException($"Element {element.FEMAP_ID} already exists.");

            base.AddElement(element);
            element.MyMesh = this;
            _ElementIndex[element.FEMAP_ID] = element;
            _MaxElementID = Math.Max(_MaxElementID, element.FEMAP_ID);
            return element;
        }

        public bool RemoveNode(FEMAP_Node node)
        {
            if (!base.RemoveNode(node)) return false;
            _NodeIndex.Remove(node.FEMAP_ID);
            if (node.FEMAP_ID == _MaxNodeID) _MaxNodeID = _NodeIndex.Keys.DefaultIfEmpty(0).Max();
            return true;
        }

        public bool RemoveElement(FEMAP_Element element)
        {
            if (!base.RemoveElement(element)) return false;
            _ElementIndex.Remove(element.FEMAP_ID);
            if (element.FEMAP_ID == _MaxElementID) _MaxElementID = _ElementIndex.Keys.DefaultIfEmpty(0).Max();
            return true;
        }

        public new void Clear()
        {
            base.Clear();
            _NodeIndex.Clear();
            _ElementIndex.Clear();
            _MaxNodeID = 0;
            _MaxElementID = 0;
        }
        #endregion
        //  *****************************************************************************************
    }
}
