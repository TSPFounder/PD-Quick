using System;
using System.Collections.Generic;
using System.Runtime.Versioning;
using Applications;

namespace FEMAP_Library
{
    public class FEMAP_App : ApplicationClass
    {
        //  *****************************************************************************************
        //  FEMAP_APP CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_App()
        {
            AppName = "FEMAP";
            MyExtensions = new List<string> { ".modfem", ".neu" };
            CurrentExtensionType = ".modfem";
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Models
        public FEMAP_Model? CurrentModel { get; set; }
        public List<FEMAP_Model> MyModels { get; set; } = new();
        //
        //  Live FEMAP session (null until Launch or Attach)
        public FEMAP_Connection? Connection { get; private set; }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public FEMAP_Model NewModel(string name, string path = "") => RegisterModel(new FEMAP_Model(name, path));
        //
        //  Track a model under this application and make it current
        public FEMAP_Model RegisterModel(FEMAP_Model model)
        {
            ArgumentNullException.ThrowIfNull(model);
            model.Application = this;
            if (!MyModels.Contains(model)) MyModels.Add(model);
            if (!AppFiles.Contains(model)) AppFiles.Add(model);
            CurrentModel = model;
            return model;
        }

        //
        //  FEMAP session
        [SupportedOSPlatform("windows")]
        public FEMAP_Connection Launch(bool visible = true) => ReplaceConnection(FEMAP_Connection.Launch(visible));

        [SupportedOSPlatform("windows")]
        public FEMAP_Connection Attach() => ReplaceConnection(FEMAP_Connection.Attach());
        //
        //  Write the current model into the model open in FEMAP
        [SupportedOSPlatform("windows")]
        public FEMAP_TransferReport ExportCurrentModel()
        {
            var model = CurrentModel ?? throw new InvalidOperationException("There is no current model to export.");
            return RequireConnection().Export(model);
        }
        //
        //  Read the model open in FEMAP and make it current
        [SupportedOSPlatform("windows")]
        public FEMAP_Model ImportModel(string? name = null, bool includeResults = true) =>
            RegisterModel(RequireConnection().Import(name, includeResults));

        [SupportedOSPlatform("windows")]
        public void Disconnect()
        {
            Connection?.Dispose();
            Connection = null;
        }

        [SupportedOSPlatform("windows")]
        private FEMAP_Connection ReplaceConnection(FEMAP_Connection connection)
        {
            Disconnect();
            return Connection = connection;
        }

        private FEMAP_Connection RequireConnection() =>
            Connection ?? throw new InvalidOperationException("Not connected to FEMAP; call Launch or Attach first.");

        public bool CloseModel(FEMAP_Model model)
        {
            AppFiles.Remove(model);
            bool removed = MyModels.Remove(model);
            if (ReferenceEquals(CurrentModel, model))
                CurrentModel = MyModels.Count > 0 ? MyModels[^1] : null;
            return removed;
        }
        #endregion
        //  *****************************************************************************************
    }
}
