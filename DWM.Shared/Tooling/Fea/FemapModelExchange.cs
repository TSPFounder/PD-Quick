// FemapModelExchange.cs
// Moves models and results between FEMAP and FEMAP_Library's typed FEMAP_Model.
//
// WHAT THIS ADDS TO THE EXISTING FEA CHAIN, AND WHAT IT LEAVES ALONE
//
// FemapPostProcessor and FemapModelEditor put a deck on someone's screen. They are unchanged
// and remain the path the ToolWorkspace buttons use. This class does the other half: it gets
// the model and its results back OUT of FEMAP as objects -- nodes, elements, properties,
// constraint and load sets, analysis sets, and every output vector FEMAP read from the .op2.
//
// That is what a second solver needs. MYSTRAN cannot solve nonlinear problems and an NX
// Nastran license is not available, so nonlinear work has to come from solvers PD Quick
// drives itself (FEmPSE through MATLAB, or a batch solver such as CalculiX). Each of those
// needs a model to read and a place to put its answers; FEMAP_Model is both, and FEMAP stays
// the mesher and the viewer:
//
//     FEMAP mesh  ->  FEMAP_Model  ->  solver adapter  ->  FEMAP_OutputSet  ->  FEMAP
//
// It also means results no longer have to be scraped from the .f06 one table layout at a
// time: FEMAP already reads the .op2, and Import hands back the numbers it read.
//
// THE LIFETIME RULE IS FemapComSession's. FEMAP is left open by default, because the user is
// usually meant to end up looking at the model; a caller that launched a private FEMAP (a
// smoke test, say) passes leaveFemapOpen: false.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using FEMAP_Library;

namespace DWM.Shared.Tooling.Fea
{
    public sealed class FemapExchangeResult
    {
        public ToolRun Run { get; init; } = null!;

        /// <summary>The model read from FEMAP, or for WriteDeck the model that was written.</summary>
        public FEMAP_Model? Model { get; init; }

        /// <summary>What crossed the COM boundary, and what could not be mapped.</summary>
        public FEMAP_TransferReport? Transfer { get; init; }

        public bool AttachedToExistingFemap { get; init; }
        public string? DeckPath { get; init; }
        public string? ResultsPath { get; init; }

        public bool Succeeded => Run.ProducedUsableOutput && Model is not null;
    }

    [SupportedOSPlatform("windows")]
    public sealed class FemapModelExchange
    {
        /// <summary>Skipped-entity notes beyond this many are summarised, not listed.</summary>
        public const int MaxListedSkips = 10;

        private readonly Func<FEMAP_Connection> _connect;
        private readonly bool _leaveFemapOpen;

        /// <param name="connect">
        /// Supplies the FEMAP session. Defaults to attaching to a running FEMAP and starting one
        /// otherwise; FEMAP_Connection starts it from its install folder, which is the only way
        /// FEMAP 10.2 survives startup (the same finding FemapComSession records).
        /// </param>
        /// <param name="leaveFemapOpen">
        /// True leaves FEMAP running afterwards, including one this call started.
        /// </param>
        public FemapModelExchange(Func<FEMAP_Connection>? connect = null, bool leaveFemapOpen = true)
        {
            _connect = connect ?? (() => FEMAP_Connection.AttachOrLaunch(visible: true));
            _leaveFemapOpen = leaveFemapOpen;
        }

        /// <summary>
        /// Load a solved deck and its results into FEMAP, then read both back as a FEMAP_Model.
        /// </summary>
        /// <param name="resultsPath">The .op2 (or .f06). Defaults to the deck's stem + .OP2, where MYSTRAN writes it.</param>
        /// <param name="startNewModel">
        /// Open the deck as a new model rather than reading it into the open one. Defaults to
        /// false for FemapPostProcessor's reason: replacing whatever the user has open is the
        /// one outcome here that cannot be undone. Without it, a repeat load collides with the
        /// first (duplicate output sets), which is confusing but loses nothing.
        /// </param>
        public FemapExchangeResult LoadSolvedDeck(
            string deckPath, string? resultsPath = null, bool startNewModel = false, string stageId = "fea-solve")
        {
            if (string.IsNullOrWhiteSpace(deckPath))
                throw new ArgumentException("A deck path is required.", nameof(deckPath));

            var startedUtc = DateTime.UtcNow;
            deckPath = Path.GetFullPath(deckPath);
            resultsPath = Path.GetFullPath(resultsPath ?? Path.Combine(
                Path.GetDirectoryName(deckPath)!, Path.GetFileNameWithoutExtension(deckPath) + ".OP2"));

            // Both files are checked before FEMAP is touched: a missing file is a statement about
            // the solve, and launching FEMAP to discover it would cost half a minute.
            if (!File.Exists(deckPath))
                return Failed(stageId, startedUtc, $"Deck not found: {deckPath}", deckPath, resultsPath);
            if (!File.Exists(resultsPath))
                return Failed(stageId, startedUtc,
                    $"No results file at {resultsPath}.\n\nSolve the deck first; there would be no results to read back.",
                    deckPath, resultsPath);

            return WithFemap(stageId, startedUtc, deckPath, resultsPath, Array.Empty<string>(), femap =>
            {
                // Model before results: the .op2 carries results only and needs the mesh to land on.
                // A clean load goes through File > Open, which starts a model; FEMAP 10.2 can
                // refuse feFileNew() with an internal application error.
                if (startNewModel) femap.OpenModel(deckPath);
                else femap.ReadNastranModel(deckPath);
                femap.ReadNastranResults(resultsPath);

                var model = femap.Import(Path.GetFileNameWithoutExtension(deckPath), includeResults: true);
                if (model.MyOutputSets.Count == 0)
                    throw new FEMAP_Exception(
                        $"FEMAP read {Path.GetFileName(resultsPath)} but no output sets came back. " +
                        "Check the solve's .f06 for a FATAL; the results file may predate this deck.");
                return model;
            });
        }

        /// <summary>Read the model currently open in FEMAP.</summary>
        public FemapExchangeResult ImportOpenModel(string? name = null, bool includeResults = true, string stageId = "fea-model")
        {
            var startedUtc = DateTime.UtcNow;
            return WithFemap(stageId, startedUtc, null, null, Array.Empty<string>(),
                femap => femap.Import(name, includeResults));
        }

        /// <summary>
        /// Write a FEMAP_Model into FEMAP and have FEMAP write it as a Nastran deck, for MYSTRAN
        /// or any other solver that reads the Nastran dialect.
        /// </summary>
        /// <param name="analysisSetId">
        /// The model's analysis set to write. It must target a Nastran solver; FEMAP otherwise
        /// opens dialogs to collect the options, which nothing here could answer.
        /// </param>
        /// <param name="startNewModel">
        /// Start a new FEMAP model first. When false, the open FEMAP model must be empty -- the
        /// deck is written from the whole FEMAP model, so anything already there would be
        /// solved too, and replacing it silently is not this class's call to make.
        /// </param>
        public FemapExchangeResult WriteDeck(
            FEMAP_Model model, string deckPath, int analysisSetId, bool startNewModel = false,
            NastranDialect dialect = NastranDialect.MSC, string stageId = "fea-deck")
        {
            ArgumentNullException.ThrowIfNull(model);
            if (string.IsNullOrWhiteSpace(deckPath))
                throw new ArgumentException("A deck path is required.", nameof(deckPath));

            var startedUtc = DateTime.UtcNow;
            deckPath = Path.GetFullPath(deckPath);

            var set = FEMAP_EntityList.Find(model.MyAnalysisSets, analysisSetId);
            if (set is null)
                return Failed(stageId, startedUtc, $"The model has no analysis set {analysisSetId}.", deckPath, null);
            if (set.AnalysisProgram is not (FEMAP_AnalysisSet.AnalysisProgramEnum.MSC_Nastran or FEMAP_AnalysisSet.AnalysisProgramEnum.Simcenter_Nastran))
                return Failed(stageId, startedUtc,
                    $"{set} targets {set.AnalysisProgram}; a Nastran deck needs a Nastran analysis set.", deckPath, null);

            var issues = model.Validate();
            if (issues.Count > 0)
                return Failed(stageId, startedUtc,
                    "The model is not ready to write:\n  " + string.Join("\n  ", issues.Take(MaxListedSkips)), deckPath, null);

            return WithFemap(stageId, startedUtc, deckPath, null, new[] { deckPath }, femap =>
            {
                if (startNewModel)
                    femap.NewModel();
                else if (!femap.IsModelEmpty())
                    throw new FEMAP_Exception(
                        "The model open in FEMAP is not empty, and the deck is written from the whole " +
                        "FEMAP model. Close or save it, or pass startNewModel: true.");

                femap.Export(model);
                femap.WriteNastran(deckPath, analysisSetId, dialect);
                return model;
            });
        }

        private FemapExchangeResult WithFemap(
            string stageId, DateTime startedUtc, string? deckPath, string? resultsPath,
            IReadOnlyList<string> expectedOutputs, Func<FEMAP_Connection, FEMAP_Model> work)
        {
            FEMAP_Model model;
            FEMAP_TransferReport? transfer;
            bool attached;
            try
            {
                using var femap = _connect();
                attached = !femap.OwnsProcess;
                if (_leaveFemapOpen) femap.Detach();

                model = work(femap);
                transfer = femap.LastReport;
            }
            catch (Exception ex) when (ex is FEMAP_Exception or IOException or InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                return Failed(stageId, startedUtc, ex.Message, deckPath, resultsPath);
            }

            //  Skipped entities are warnings, not failures: the transfer carried everything it
            //  could map, and each note names what it could not.
            var warnings = new List<string>();
            if (transfer is not null && !transfer.IsComplete)
            {
                warnings.AddRange(transfer.Skipped.Take(MaxListedSkips));
                if (transfer.Skipped.Count > MaxListedSkips)
                    warnings.Add($"... and {transfer.Skipped.Count - MaxListedSkips} more entities FEMAP_Library could not map.");
            }

            return new FemapExchangeResult
            {
                Run = ToolRun.Complete(stageId, ToolRegistry.Femap, startedUtc,
                    expectedOutputs: expectedOutputs,
                    warnings: warnings,
                    resolvedVia: $"FEMAP_Library ({FEMAP_Connection.ProgID}){(transfer is null ? "" : ": " + transfer)}"),
                Model = model,
                Transfer = transfer,
                AttachedToExistingFemap = attached,
                DeckPath = deckPath,
                ResultsPath = resultsPath
            };
        }

        private static FemapExchangeResult Failed(
            string stageId, DateTime startedUtc, string message, string? deckPath, string? resultsPath) => new()
        {
            Run = ToolRun.Complete(stageId, ToolRegistry.Femap, startedUtc,
                Array.Empty<string>(), failureMessage: message),
            DeckPath = deckPath,
            ResultsPath = resultsPath
        };
    }
}
