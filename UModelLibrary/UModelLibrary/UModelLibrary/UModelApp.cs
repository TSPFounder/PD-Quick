using System;
using System.Collections.Generic;

namespace SysML
{
    public class UModelApp()
    {
        public string Name => "UModel";

        // Held as dynamic so all COM calls go through IDispatch (late binding).
        // UModel 2026 exposes its automation via IDispatch; casting to the strongly-
        // typed IApplication interface fails with E_NOINTERFACE because the IID in
        // UModel.tlb does not match what the running COM server actually registers.
        public dynamic? CurrentApplication { get; set; }

        public UModelDocument? CurrentDocument { get; set; }

        /// <summary>
        /// Diagnostic: the last error message from a failed CreateUModelApp() call.
        /// </summary>
        public string LastError { get; private set; } = string.Empty;

        public bool CreateUModelApp()
        {
            // Try ProgIDs from newest to oldest so we pick up whatever version
            // of UModel is currently installed.
            string[] progIds =
            [
                "UModel_x64.Application",   // 64-bit install (UModel 2026+)
                "UModel_x64.Application.1", // version-specific alias
                "UModel.Application",       // 32-bit / older installs
                "UModel2026.Application",
                "UModel2025.Application",
                "UModel2024.Application",
                "UModel2023.Application",
                "UModel2022.Application",
            ];

            Type? appType = null;
            foreach (var id in progIds)
            {
                appType = Type.GetTypeFromProgID(id, throwOnError: false);
                if (appType != null) break;
            }

            if (appType == null)
            {
                LastError = "None of the following ProgIDs were found in the registry: " +
                            string.Join(", ", progIds) + ". " +
                            "Make sure Altova UModel is installed and run once as Administrator " +
                            "(or run 'UModel.exe /register' from an elevated prompt).";
                return false;
            }

            try
            {
                object? instance = Activator.CreateInstance(appType);
                if (instance == null)
                {
                    LastError = $"Activator.CreateInstance returned null for type '{appType.FullName}'.";
                    return false;
                }

                // Assign as dynamic — IDispatch late binding, no QueryInterface for IApplication.
                CurrentApplication = (dynamic)instance;
                CurrentApplication.Visible = true;
                return true;
            }
            catch (Exception ex)
            {
                LastError = $"COM activation succeeded (type '{appType.FullName}') but failed during " +
                            $"Visible assignment: {ex.GetType().Name}: {ex.Message}";
                return false;
            }
        }
    }
}
