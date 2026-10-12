using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace AircraftObjects
{
    public class HorizontalStabilizer
    {
        public HorizontalStabilizer()
        {
            Thicknesses = new List<Double>();
            CrossSectionAreas = new List<Double>();
            MyComponents = new List<CAD_Component>();
            Airfoils = new List<Airfoil>();
            MyElevators = new List<Elevator>();
        }

        public List<Structures.Spar> Spars { get; } = new();
        public List<Structures.Rib> Ribs { get; } = new();
        public List<Structures.Skin> Skins { get; } = new();
        public List<Structures.Stringer> Stringers { get; } = new();
        public List<Structures.StructuralElement> LeadingEdges { get; } = new();
        public List<Structures.StructuralElement> TrailingEdges { get; } = new();
        public List<Structures.StructuralElement> Tips { get; } = new();
        public List<Structures.StructuralElement> AttachmentFittings { get; } = new();
        public List<Structures.Fastener> Fasteners { get; } = new();
        public List<Structures.StructuralElement> BondedJoints { get; } = new();
        public List<Structures.StructuralElement> TrimMechanisms { get; } = new();
        public List<Structures.StructuralElement> BalanceWeights { get; } = new();
        public List<SE_System> ElevatorSubsystems { get; } = new();
        public List<SE_System> TrimSubsystems { get; } = new();
        public List<SE_System> BalanceWeightSubsystems { get; } = new();

        /// <summary>Creates editable placeholders; ordinary constructors stay empty for JSON loading.</summary>
        public static HorizontalStabilizer CreateSubassemblyTemplate(string name, string id)
        {
            var model = new HorizontalStabilizer { Name = name, ID = id, Description = "Horizontal stabilizer template; dimensions and materials require engineering input." };
            for (var i = 1; i <= 3; i++)
            {
                model.Spars.Add(Item<Structures.Spar>("Spar", i));
                model.Ribs.Add(Item<Structures.Rib>("Rib", i));
                model.Skins.Add(Item<Structures.Skin>("Skin", i));
                model.Stringers.Add(Item<Structures.Stringer>("Stringer", i));
                model.LeadingEdges.Add(Item<Structures.StructuralElement>("LeadingEdge", i));
                model.TrailingEdges.Add(Item<Structures.StructuralElement>("TrailingEdge", i));
                model.Tips.Add(Item<Structures.StructuralElement>("Tip", i));
                model.AttachmentFittings.Add(Item<Structures.StructuralElement>("AttachmentFitting", i));
                var fastener = Item<Structures.Fastener>("Fastener", i); fastener.Name = "Fastener" + i;
                model.Fasteners.Add(fastener);
                model.BondedJoints.Add(Item<Structures.StructuralElement>("BondedJoint", i));
                model.TrimMechanisms.Add(Item<Structures.StructuralElement>("TrimMechanism", i));
                model.BalanceWeights.Add(Item<Structures.StructuralElement>("BalanceWeight", i));
                model.MyElevators.Add(new Elevator { Name = "Elevator" + i });
            }
            return model;
        }

        private static T Item<T>(string prefix, int index) where T : Structures.StructuralElement, new() =>
            new T { MyCAD_Model = new CAD_Model { Name = prefix + index, Description = "Editable subassembly template; dimensions and material are not specified.", ModelType = CAD_Model.CAD_ModelTypeEnum.Assembly } };
        public String Name { get; set; } = String.Empty;

        public String ID { get; set; } = String.Empty;

        public String Description { get; set; } = String.Empty;

        public String Version { get; set; } = String.Empty;

        public Double Length { get; set; }

        public Double Width { get; set; }

        public List<Double> Thicknesses { get; }

        public List<Double> CrossSectionAreas { get; }

        public Double Area { get; set; }

        public List<Airfoil> Airfoils { get; }

        public Aircraft? MyAircraft { get; set; }

        public List<Elevator> MyElevators { get; }

        public CAD_Model? MyCAD_Model { get; set; }

        public CAD_Assembly? MyAssembly { get; set; }

        public List<CAD_Component> MyComponents { get; }

        public SE_System? MySoI { get; set; }

        public SE_System? MySoS { get; set; }
    }
}
