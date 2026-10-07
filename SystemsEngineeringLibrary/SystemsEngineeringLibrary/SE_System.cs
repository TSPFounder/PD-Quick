#nullable enable

using System;
using System.Collections.Generic;
using Mathematics;
using CAD;
using Documents;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;

namespace SE_Library
{
    /// <summary>
    /// Refactored system aggregate with safe defaults, read-only collections,
    /// and helper methods for managing associations.
    /// </summary>
    public class SE_System
    {
        // -----------------------------
        // Enums
        // -----------------------------
        public enum SystemTypeEnum
        {
            SoS = 0,
            SoI,
            Subsystem,
            ConfigurationItem,
            Other,
            FoS = 5
        }


        // -----------------------------
        // Backing stores (mutable privately, exposed read-only)
        // -----------------------------
        public List<Person> MyUsers { get; set; } = new();
        /*
        public List<CAD_Parameter> MyParameters { get; set; }
        public List<CAD.Dimension> MyDimensions { get; set; }
        public List<SystemRequirement> MyRequirements { get; set; }
        
        public List<SensorGroup> MySensorGroups { get; set; }
        public List<Controller> MyControllers { get; set; }
        public List<Plant> MyPlants { get; set; }
        public List<CAD_Model> MyCADModels { get; set; }
        public List<SE_SystemModel> MySystemModels { get; set; }
        public List<CAD_Assembly> MySubassemblies { get; set; }
        */

        private readonly List<CAD_Parameter> _parameters = new();
        private readonly List<CAD_Dimension> _dimensions = new();
        private readonly List<SE_Test> _tests = new();
        private readonly List<SE_Interface> _interfaces = new();
        private readonly List<SystemRequirement> _requirements = new();
        private readonly List<SensorGroup> _sensorGroups = new();
        private readonly List<Controller> _controllers = new();
        private readonly List<Plant> _plants = new();
        private readonly List<CAD_Model> _cadModels = new();
        private readonly List<SE_SystemModel> _systemModels = new();
        private readonly List<CAD_Assembly> _mySubassemblies = new();
        private readonly List<SE_System> _subsystems = new();
        /*
        private readonly List<DWM_Design> _designs = new();
        private readonly List<DWM_Analysis> _analyses = new();        
        private readonly List<DWM_Inspection> _inspections = new();        
        */

        // -----------------------------
        // Construction
        // -----------------------------
        public SE_System()
        {
            MyUsers = new List<Person>();
            // Seed a default sensor group so CreateBarometer has a container.
            var defaultGroup = new SensorGroup();
            //SensorGroups.Add(defaultGroup);
            CurrentSensorGroup = defaultGroup;
        }

        public SE_System(string? id, string? name = null) : this()
        {
            ID = id;
            string Name = name;
        }

        // -----------------------------
        // Identity / metadata
        // -----------------------------
        public string? Name { get; set; }
        public string? Version { get; set; }
        public string? Description { get; set; }
        public string? ID { get; set; }
        public string? SystemCategoryName { get; set; }
        public SystemTypeEnum SystemType { get; set; } = SystemTypeEnum.Other;

        // WBS / flags
        public short WBS_Level { get; set; }
        public bool IsPurchasedPart { get; set; }

        // -----------------------------
        // Current/Scalar references
        // -----------------------------

        public CAD_Parameter? CurrentParameter { get; set; }
        public CAD_Dimension? CurrentDimension { get; set; }
        public SystemRequirement? CurrentRequirement { get; set; }
        public Person? CurrentUser { get; set; }
        public SensorGroup? CurrentSensorGroup { get; set; }
        public Controller? CurrentController { get; set; }
        public Plant? CurrentPlant { get; set; }
        public CAD_Model? CurrentCADModel { get; set; }
        public SE_SystemModel? CurrentSystemModel { get; set; }


        public SE_Test? CurrentTest { get; set; }
        public SE_Interface? CurrentInterface { get; set; }
        /*
        public DWM_Design? CurrentDesign { get; set; }
        public DWM_Analysis? CurrentAnalysis { get; set; }        
        public DWM_Inspection? CurrentInspection { get; set; }        
        public SimscapeElement? CurrentSimscapeElement { get; set; }
        */

        // Other singletons
        public CAD_Parameter? Weight { get; set; }
        public CAD_Assembly? MyAssembly { get; set; }
        public WorkBreakdownStructure? MyWBS { get; set; }
        /*
        public DWM_SystemManager? MySysMgr { get; set; }
        public DWM_Interface? MyUserInterface { get; set; }
        public SimulinkBlock? MySimulinkBlock { get; set; }
        public SimscapeElement? MySimscapeElement { get; set; }
        */

        //  Lists (read-only exposures)
        public IReadOnlyList<CAD_Parameter> Parameters => _parameters;
        public IReadOnlyList<CAD_Dimension> Dimensions => _dimensions;
        public IReadOnlyList<SE_Test> Tests => _tests;
        public IReadOnlyList<SE_Interface> Interfaces => _interfaces;
        public IReadOnlyList<SensorGroup> SensorGroups =>  _sensorGroups;
        public IReadOnlyList<Controller> Controllers => _controllers;
        public IReadOnlyList<Plant> Plants => _plants;
        public IReadOnlyList<CAD_Model> CAD_Models => _cadModels;
        public IReadOnlyList<SE_SystemModel> SystemModels => _systemModels;
        public IReadOnlyList<CAD_Assembly> Subassemblies => _mySubassemblies;
        public IReadOnlyList<SE_System> Subsystems => _subsystems;
        /*
        public IReadOnlyList<DWM_Design> Designs => _designs;
        public IReadOnlyList<DWM_Analysis> Analyses => _analyses;
        public IReadOnlyList<DWM_Inspection> Inspections => _inspections;        
        public IReadOnlyList<DWM_Component> InterfacingComponents => _interfacingComponents;
        public IReadOnlyList<SimscapeElement> SimscapeElements => _simscapeElements;
        */

        // -----------------------------
        // Helper methods (idempotent adds; safe removes)
        // -----------------------------

        //  Parameters ****
        public void AddParameter(CAD_Parameter p)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            if (!_parameters.Contains(p)) _parameters.Add(p);
        }
        public bool RemoveParameter(CAD_Parameter p) => p is not null && _parameters.Remove(p);

        //  Dimensions ****
        public void AddDimension(CAD_Dimension d)
        {
            if (d is null) throw new ArgumentNullException(nameof(d));
            if (!_dimensions.Contains(d)) _dimensions.Add(d);
        }
        public bool RemoveDimension(CAD_Dimension d) => d is not null && _dimensions.Remove(d);

        //  Requirements ****
        public void AddRequirement(SystemRequirement r)
        {
            if (r is null) throw new ArgumentNullException(nameof(r));
            if (!_requirements.Contains(r)) _requirements.Add(r);
        }
        public bool RemoveRequirement(SystemRequirement r) => r is not null && _requirements.Remove(r);

        //  Users ****
        public void AddUser(Person person)
        {
            if (person is null) throw new ArgumentNullException(nameof(person));
            if (!MyUsers.Contains(person)) MyUsers.Add(person);
        }
        public bool RemoveUser(Person person) => person is not null && MyUsers.Remove(person);

        //  Sensor Groups ****
        public void AddSensorGroup(SensorGroup group)
        {
            if (group is null) throw new ArgumentNullException(nameof(group));
            if (!_sensorGroups.Contains(group)) _sensorGroups.Add(group);
        }
        public bool RemoveSensorGroup(SensorGroup group) => group is not null && _sensorGroups.Remove(group);

        //  Controllers ****
        public void AddController(Controller c)
        {
            if (c is null) throw new ArgumentNullException(nameof(c));
            if (!_controllers.Contains(c)) _controllers.Add(c);
        }
        public bool RemoveController(Controller c) => c is not null && _controllers.Remove(c);

        //  Plants ****
        public void AddPlant(Plant p)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            if (!_plants.Contains(p)) _plants.Add(p);
        }
        public bool RemovePlant(Plant p) => p is not null && _plants.Remove(p);

        //  CAD Models ****
        public void AddCadModel(CAD_Model m)
        {
            if (m is null) throw new ArgumentNullException(nameof(m));
            if (!_cadModels.Contains(m)) _cadModels.Add(m);
        }
        public bool RemoveCadModel(CAD_Model m) => m is not null && _cadModels.Remove(m);

        //  System Models ****
        public void AddSystemModel(SE_SystemModel m)
        {
            if (m is null) throw new ArgumentNullException(nameof(m));
            if (!_systemModels.Contains(m)) _systemModels.Add(m);
        }
        public bool RemoveSystemModel(SE_SystemModel m) => m is not null && _systemModels.Remove(m);

        //  Subassemblies ****
        public void AddSubassembly(CAD_Assembly a)
        {
            if (a is null) throw new ArgumentNullException(nameof(a));
            if (!_mySubassemblies.Contains(a)) _mySubassemblies.Add(a);
        }
        public bool RemoveSubassembly(CAD_Assembly a) => a is not null && _mySubassemblies.Remove(a);

        //  Subsystems ****
        public void AddSubsystem(SE_System subsystem)
        {
            if (subsystem is null) throw new ArgumentNullException(nameof(subsystem));
            if (ReferenceEquals(subsystem, this) ||
                (!string.IsNullOrWhiteSpace(ID) && string.Equals(ID, subsystem.ID, StringComparison.Ordinal)))
                throw new ArgumentException("A system cannot contain itself.", nameof(subsystem));
            if (!_subsystems.Any(existing => ReferenceEquals(existing, subsystem) ||
                (!string.IsNullOrWhiteSpace(existing.ID) && string.Equals(existing.ID, subsystem.ID, StringComparison.Ordinal))))
                _subsystems.Add(subsystem);
        }
        public bool RemoveSubsystem(SE_System subsystem) => subsystem is not null &&
            _subsystems.RemoveAll(existing => ReferenceEquals(existing, subsystem) ||
                (!string.IsNullOrWhiteSpace(existing.ID) && string.Equals(existing.ID, subsystem.ID, StringComparison.Ordinal))) > 0;

        //  Tests ****
        public void AddTest(SE_Test t)
        {
            if (t is null) throw new ArgumentNullException(nameof(t));
            if (!_tests.Contains(t)) _tests.Add(t);
        }
        public bool RemoveTest(SE_Test t) => t is not null && _tests.Remove(t);

        //  Interfaces ****
        public void AddInterface(SE_Interface i)
        {
            if (i is null) throw new ArgumentNullException(nameof(i));
            if (!_interfaces.Contains(i)) _interfaces.Add(i);
        }
        public bool RemoveInterface(SE_Interface i) => i is not null && _interfaces.Remove(i);

        /*
        public void AddDesign(DWM_Design d)
        {
            if (d is null) throw new ArgumentNullException(nameof(d));
            if (!_designs.Contains(d)) _designs.Add(d);
        }
        public bool RemoveDesign(DWM_Design d) => d is not null && _designs.Remove(d);

        public void AddAnalysis(DWM_Analysis a)
        {
            if (a is null) throw new ArgumentNullException(nameof(a));
            if (!_analyses.Contains(a)) _analyses.Add(a);
        }
        public bool RemoveAnalysis(DWM_Analysis a) => a is not null && _analyses.Remove(a);

        
        public void AddInspection(SE_Inspection i)
        {
            if (i is null) throw new ArgumentNullException(nameof(i));
            if (!_inspections.Contains(i)) _inspections.Add(i);
        }
        public bool RemoveInspection(DWM_Inspection i) => i is not null && _inspections.Remove(i);      


        public void AddInterfacingComponent(DWM_Component c)
        {
            if (c is null) throw new ArgumentNullException(nameof(c));
            if (!_interfacingComponents.Contains(c)) _interfacingComponents.Add(c);
        }
        public bool RemoveInterfacingComponent(DWM_Component c) => c is not null && _interfacingComponents.Remove(c);

        public void AddSimscapeElement(SimscapeElement e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (!_simscapeElements.Contains(e)) _simscapeElements.Add(e);
        }
        public bool RemoveSimscapeElement(SimscapeElement e) => e is not null && _simscapeElements.Remove(e);
        */

        // -----------------------------
        // Convenience actions
        // -----------------------------        

        /// <summary>Minimal sanity check (Id or Name required).</summary>
        public bool IsValid(out string? reason)
        {
            if (string.IsNullOrWhiteSpace(ID) && string.IsNullOrWhiteSpace(Name))
            {
                reason = "System must have an ID or Name.";
                return false;
            }
            reason = null;
            return true;
        }

        /// <summary>Clear all association lists.</summary>
        /// 

        public void ClearAllAssociations()
        {
            _tests.Clear();
            _interfaces.Clear();
            _requirements.Clear();
            _sensorGroups.Clear();
            _controllers.Clear();
            _plants.Clear();
            _cadModels.Clear();
            _parameters.Clear();
            _dimensions.Clear();
            _systemModels.Clear();
            _subsystems.Clear();
            /*
            _users.Clear();       
            _subassemblies.Clear();            
            _designs.Clear();
            _analyses.Clear();            
            _inspections.Clear();            
            _interfacingComponents.Clear();
            _simscapeElements.Clear();
            */



        }
    }
}
