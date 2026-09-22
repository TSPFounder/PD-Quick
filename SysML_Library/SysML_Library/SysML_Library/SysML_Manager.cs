using System;
using System.Collections.Generic;
using System.Linq;

namespace SysML
{
    public class SysML_Manager
    {
        public SysML_Manager(string applicationManagerName)
        {
            if (string.IsNullOrWhiteSpace(applicationManagerName))
            {
                throw new ArgumentException("Application manager name must be provided", nameof(applicationManagerName));
            }

            TheApplicationManager = applicationManagerName.Trim();
        }

        public string TheApplicationManager { get; }

        public string? MyMission { get; private set; }

        public IList<SysML_Model> Models { get; } = new List<SysML_Model>();

        public IList<SysML_Diagram> Diagrams { get; } = new List<SysML_Diagram>();

        public SysML_Model? CurrentSysML_Model { get; private set; }

        public SysML_Diagram? CurrentDiagram { get; private set; }

        public void LoadMission(string missionName)
        {
            MyMission = string.IsNullOrWhiteSpace(missionName) ? null : missionName.Trim();
        }

        public SysML_Model RegisterModel(SysML_Model model)
        {
            ArgumentNullException.ThrowIfNull(model);

            if (!Models.Contains(model))
            {
                Models.Add(model);
            }

            CurrentSysML_Model ??= model;
            SyncDiagramCache(model);
            return model;
        }

        public bool TrySetCurrentModel(SysML_Model model)
        {
            if (model is null || !Models.Contains(model))
            {
                return false;
            }

            CurrentSysML_Model = model;
            CurrentDiagram = model.CurrentDiagram;
            SyncDiagramCache(model);
            return true;
        }

        public SysML_Diagram CreateDiagramForCurrentModel(string diagramName, SysML_Diagram.DiagramTypeEnum type, string? usage = null)
        {
            if (CurrentSysML_Model is null)
            {
                throw new InvalidOperationException("Select a current model before creating diagrams.");
            }

            CurrentSysML_Model.CreateDiagram(diagramName, type, usage);
            var diagram = CurrentSysML_Model.Diagrams.Last();
            CurrentDiagram = diagram;
            SyncDiagramCache(CurrentSysML_Model);
            return diagram;
        }

        public bool TrySetCurrentDiagram(SysML_Diagram diagram)
        {
            if (diagram is null)
            {
                return false;
            }

            if (!Diagrams.Contains(diagram))
            {
                Diagrams.Add(diagram);
            }

            CurrentDiagram = diagram;
            return true;
        }

        private void SyncDiagramCache(SysML_Model model)
        {
            foreach (var diagram in model.Diagrams)
            {
                if (!Diagrams.Contains(diagram))
                {
                    Diagrams.Add(diagram);
                }
            }
        }
    }
}
