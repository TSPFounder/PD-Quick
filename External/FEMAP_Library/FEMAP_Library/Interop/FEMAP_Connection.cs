using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using femap;
using Microsoft.Win32;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_CONNECTION
    //
    //  A live session with a running FEMAP application through its COM API ("femap.model").
    //  Launch starts a new FEMAP; Attach connects to one that is already open.  Export pushes
    //  a FEMAP_Model into the model open in FEMAP and Import reads that model back.
    //
    //  The FEMAP COM types are kept internal; ComModel exposes the raw COM object for calls
    //  this class does not wrap.
    //  ************************************************************
    [SupportedOSPlatform("windows")]
    public sealed class FEMAP_Connection : IDisposable
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        public const string ProgID = "femap.model";
        private model? _Api;
        private Process? _Process;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_CONNECTION CONSTRUCTOR
        //
        //  ************************************************************
        #region
        private FEMAP_Connection(model api, Process? process)
        {
            _Api = api;
            _Process = process;
        }
        //
        //  Start a new FEMAP session and connect to it.
        //
        //  FEMAP is started directly from its install folder rather than through COM
        //  activation: COM starts the server with System32 as the working directory, and
        //  FEMAP v10.2 aborts at startup when run that way.  Because the new session is found
        //  through the Running Object Table, no other FEMAP may be running at the time.
        public static FEMAP_Connection Launch(bool visible = true, string? femapExecutable = null)
        {
            string exe = femapExecutable ?? FindExecutable()
                ?? throw new FEMAP_Exception($"FEMAP is not registered on this machine (no COM class '{ProgID}').");
            if (!File.Exists(exe))
                throw new FEMAP_Exception($"FEMAP executable '{exe}' was not found.");
            if (TryGetActive(out var running))
            {
                Marshal.FinalReleaseComObject(running);
                throw new FEMAP_Exception("FEMAP is already running; use Attach() to connect to it, or close it first.");
            }

            var process = Process.Start(new ProcessStartInfo(exe)
            {
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                UseShellExecute = false,
                WindowStyle = visible ? ProcessWindowStyle.Normal : ProcessWindowStyle.Minimized
            }) ?? throw new FEMAP_Exception($"Could not start '{exe}'.");

            var deadline = DateTime.UtcNow + StartupTimeout;
            while (!TryGetActive(out running))
            {
                if (process.HasExited)
                    throw new FEMAP_Exception($"FEMAP exited during startup (exit code {process.ExitCode}).");
                if (DateTime.UtcNow > deadline)
                    throw new FEMAP_Exception($"FEMAP did not become available within {StartupTimeout.TotalSeconds:0} s.");
                Thread.Sleep(250);
            }

            var connection = new FEMAP_Connection((model)running, process);
            connection.Visible = visible;
            return connection;
        }
        //
        //  Connect to the FEMAP session that is already running
        public static FEMAP_Connection Attach()
        {
            if (!TryGetActive(out var active))
                throw new FEMAP_Exception("No running FEMAP session was found to attach to.");
            return new FEMAP_Connection((model)active, process: null);
        }

        //
        //  Connect to a running FEMAP if there is one, otherwise start one
        public static FEMAP_Connection AttachOrLaunch(bool visible = true)
        {
            if (TryGetActive(out var active))
            {
                var connection = new FEMAP_Connection((model)active, process: null);
                connection.Visible = visible;
                return connection;
            }
            return Launch(visible);
        }

        public static bool IsInstalled => FindExecutable() is string exe && File.Exists(exe);

        public static TimeSpan StartupTimeout { get; set; } = TimeSpan.FromSeconds(90);
        //
        //  femap.exe as registered for the COM class (HKCR\CLSID\{...}\LocalServer32)
        public static string? FindExecutable()
        {
            var type = Type.GetTypeFromProgID(ProgID);
            if (type is null) return null;
            using var key = Registry.ClassesRoot.OpenSubKey($@"CLSID\{{{type.GUID}}}\LocalServer32");
            var command = (key?.GetValue(null) as string)?.Trim();
            if (string.IsNullOrEmpty(command)) return null;

            //  The command may be quoted and may carry switches after the path
            string path = command.StartsWith('"')
                ? command[1..command.IndexOf('"', 1)]
                : command.Split(' ', 2)[0];
            return Path.GetFullPath(path);
        }

        private static bool TryGetActive(out object active)
        {
            active = null!;
            try
            {
                CLSIDFromProgID(ProgID, out var clsid);
                GetActiveObject(ref clsid, IntPtr.Zero, out active);
                return active is not null;
            }
            catch (COMException)
            {
                return false;
            }
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public bool IsConnected => _Api is not null;
        //
        //  True when this connection started FEMAP.  Dispose then closes the model without
        //  saving and exits FEMAP, unless CloseOnDispose is set to false.
        public bool OwnsProcess => _Process is not null;
        public bool CloseOnDispose { get; set; } = true;
        //
        //  FEMAP version, e.g. 10.2
        public double Version => Api.feAppVersion() / 100.0;

        public bool Visible
        {
            set => Check(Api.feAppVisible(value), "show/hide FEMAP");
        }
        //
        //  Report from the most recent Export or Import
        public FEMAP_TransferReport? LastReport { get; private set; }
        //
        //  Raw COM object for calls this class does not wrap
        public object ComModel => Api;

        internal model Api => _Api ?? throw new ObjectDisposedException(nameof(FEMAP_Connection));
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Files
        public void NewModel() => Check(Api.feFileNew(), "create a new model");

        public void OpenModel(string path) => Check(Api.feFileOpen(false, path), $"open '{path}'");

        public void Save() => Check(Api.feFileSave(false), "save the model");

        public void SaveAs(string path) => Check(Api.feFileSaveAs(false, path), $"save the model as '{path}'");

        public void CloseModel(bool saveChanges) => Check(Api.feFileClose(saveChanges), "close the model");
        //
        //  True when the open model has no nodes or elements yet
        public bool IsModelEmpty()
        {
            var node = Api.feNode;
            var elem = Api.feElem;
            try
            {
                node.Reset();
                elem.Reset();
                return node.Next() != zReturnCode.FE_OK && elem.Next() != zReturnCode.FE_OK;
            }
            finally
            {
                Marshal.ReleaseComObject(elem);
                Marshal.ReleaseComObject(node);
            }
        }
        //
        //  Nastran files.  A solver's .op2 carries results only, so read the deck that produced
        //  it first; node and element IDs then line up.  The defaults are the dialects verified
        //  with MYSTRAN 19 output: the deck as MSC, the .op2 as NE.
        public void ReadNastranModel(string deckPath, NastranDialect dialect = NastranDialect.MSC)
        {
            string path = RequireFile(deckPath);
            Check(Api.feFileReadNastran((int)dialect, path), $"read the Nastran deck '{path}'");
            Api.feViewRegenerate(0);
        }

        public void ReadNastranResults(string resultsPath, NastranDialect dialect = NastranDialect.NE)
        {
            string path = RequireFile(resultsPath);
            Check(Api.feFileReadNastranResults((int)dialect, path), $"read the Nastran results '{path}'");
            Api.feViewRegenerate(0);
        }
        //
        //  Write the open model as a Nastran deck for the given analysis set.  FEMAP only writes
        //  without prompting when the active analysis set selects a Nastran solver, so the set
        //  is made active first; a set for any other solver is refused rather than letting FEMAP
        //  open a dialog nobody can answer.
        public void WriteNastran(string deckPath, int analysisSetId, NastranDialect dialect = NastranDialect.MSC)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(deckPath);
            string path = Path.GetFullPath(deckPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            var set = Api.feAnalysisMgr;
            try
            {
                Check(set.Get(analysisSetId), $"find analysis set {analysisSetId}");
                if (set.Solver is not (zAnalysisMgrProgram.FAM_NX_NASTRAN or zAnalysisMgrProgram.FAM_MSC_NASTRAN or zAnalysisMgrProgram.FAM_NE_NASTRAN))
                    throw new FEMAP_Exception($"Analysis set {analysisSetId} targets {set.Solver}, not Nastran; FEMAP would prompt for the deck options.");
            }
            finally { Marshal.ReleaseComObject(set); }

            Api.Info_ActiveID[zDataType.FT_AMGR_DIR] = analysisSetId;
            Check(Api.feFileWriteNastran((int)dialect, path), $"write the Nastran deck '{path}'");
            if (!File.Exists(path))
                throw new FEMAP_Exception($"FEMAP reported success but wrote no file at '{path}'.");
        }
        //
        //  Release this connection but leave FEMAP running, e.g. so the user can inspect results
        public void Detach() => CloseOnDispose = false;

        private static string RequireFile(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            string full = Path.GetFullPath(path);
            if (!File.Exists(full))
                throw new FileNotFoundException("File not found.", full);
            return full;
        }
        //
        //  Messages window
        public void ShowMessage(string message, bool isWarning = false) =>
            Api.feAppMessage(isWarning ? zMessageColor.FCM_WARNING : zMessageColor.FCM_NORMAL, message);
        //
        //  Write a model into the model open in FEMAP.  Entities with the same IDs are replaced.
        public FEMAP_TransferReport Export(FEMAP_Model femapModel)
        {
            LastReport = new FEMAP_ModelExporter(Api).Export(femapModel);
            return LastReport;
        }
        //
        //  Read the model open in FEMAP.  LastReport lists anything that could not be mapped.
        public FEMAP_Model Import(string? name = null, bool includeResults = true)
        {
            var importer = new FEMAP_ModelImporter(Api);
            var result = importer.Import(name, includeResults);
            LastReport = importer.Report;
            return result;
        }

        public void Dispose()
        {
            if (_Api is null) return;
            bool exit = OwnsProcess && CloseOnDispose;
            try
            {
                if (exit)
                {
                    _Api.feFileClose(false);
                    _Api.feFileExit();
                }
            }
            catch (COMException)
            {
                //  FEMAP already gone
            }
            finally
            {
                Marshal.FinalReleaseComObject(_Api);
                _Api = null;
            }
            //
            //  FEMAP can linger after feFileExit; stop the process this connection started
            if (exit && _Process is not null)
            {
                if (!_Process.WaitForExit(ExitTimeout) && !_Process.HasExited)
                    _Process.Kill();
            }
            _Process?.Dispose();
            _Process = null;
        }

        public static TimeSpan ExitTimeout { get; set; } = TimeSpan.FromSeconds(10);

        internal static void Check(zReturnCode code, string action)
        {
            if (code != zReturnCode.FE_OK)
                throw new FEMAP_Exception($"FEMAP could not {action} ({code}).", (int)code);
        }

        [DllImport("ole32.dll", PreserveSig = false)]
        private static extern void CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string progId, out Guid clsid);

        [DllImport("oleaut32.dll", PreserveSig = false)]
        private static extern void GetActiveObject(ref Guid clsid, IntPtr reserved,
                                                   [MarshalAs(UnmanagedType.IUnknown)] out object active);
        #endregion
        //  *****************************************************************************************
    }


    //  *****************************************************************************************
    //  NASTRANDIALECT
    //
    //  FEMAP's "brand" argument for Nastran file I/O (FEMAP v10.2 API reference 3.4.4.5)
    //  ************************************************************
    public enum NastranDialect
    {
        MSC = 0,
        NE = 1,
        UAI = 2,
        CSA = 3,
        SSS = 4,
        Cosmic = 5,
        ME = 6,
        VR = 7,
        NX = 8
    }
    //  *****************************************************************************************


    //  *****************************************************************************************
    //  FEMAP_EXCEPTION
    //
    //  A FEMAP API call failed.  ReturnCode is FEMAP's zReturnCode value (0 = FE_FAIL,
    //  4 = FE_NOT_EXIST, ...) or null when the failure was not a FEMAP return code.
    //  ************************************************************
    public class FEMAP_Exception : Exception
    {
        public FEMAP_Exception(string message) : base(message) { }

        public FEMAP_Exception(string message, Exception inner) : base(message, inner) { }

        public FEMAP_Exception(string message, int returnCode) : base(message)
        {
            ReturnCode = returnCode;
        }

        public int? ReturnCode { get; }
    }
}
