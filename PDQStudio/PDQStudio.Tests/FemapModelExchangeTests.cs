// FemapModelExchangeTests.cs
// Covers FemapModelExchange without FEMAP.
//
// What can be tested here is everything that happens before FEMAP is touched: a missing file,
// an analysis set that is not there or is not Nastran, a model that would not solve. Each must
// fail without starting FEMAP, because a launch costs the user half a minute and a FEMAP
// window they did not ask for. The FEMAP side itself is exercised by tools/FemapLibrarySmoke
// against the installed FEMAP 10.2 and MYSTRAN.

using System;
using System.IO;
using System.Runtime.Versioning;
using DWM.Shared.Tooling;
using DWM.Shared.Tooling.Fea;
using FEMAP_Library;
using Xunit;

namespace PDQStudio.Tests
{
    [SupportedOSPlatform("windows")]
    public sealed class FemapModelExchangeTests : IDisposable
    {
        private readonly string _dir;
        private int _connections;

        public FemapModelExchangeTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "dwm_femap_exchange_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); }
            catch (IOException) { }
        }

        //  A connection factory that records being called and never reaches FEMAP
        private FemapModelExchange Exchange() => new(() =>
        {
            _connections++;
            throw new FEMAP_Exception("FEMAP is not available in tests.");
        });

        private string Touch(string name)
        {
            var path = Path.Combine(_dir, name);
            File.WriteAllText(path, "");
            return path;
        }

        [Fact]
        public void MissingDeck_FailsBeforeFemapIsStarted()
        {
            var result = Exchange().LoadSolvedDeck(Path.Combine(_dir, "absent.dat"));

            Assert.False(result.Succeeded);
            Assert.Equal(ToolRunStatus.Failed, result.Run.Status);
            Assert.Contains("Deck not found", result.Run.FailureMessage);
            Assert.Equal(0, _connections);
        }

        [Fact]
        public void MissingResults_FailsBeforeFemapIsStarted_AndNamesTheDerivedPath()
        {
            var deck = Touch("tower.dat");

            var result = Exchange().LoadSolvedDeck(deck);

            Assert.False(result.Succeeded);
            Assert.Contains(Path.Combine(_dir, "tower.OP2"), result.Run.FailureMessage);
            Assert.Equal(0, _connections);
        }

        [Fact]
        public void ConnectionFailure_IsReportedAsAFailedRun_NotThrown()
        {
            var deck = Touch("tower.dat");
            Touch("tower.OP2");

            var result = Exchange().LoadSolvedDeck(deck);

            Assert.Equal(1, _connections);
            Assert.False(result.Succeeded);
            Assert.Contains("not available in tests", result.Run.FailureMessage);
            Assert.Equal(ToolRegistry.Femap, result.Run.ToolId);
        }

        [Fact]
        public void WriteDeck_UnknownAnalysisSet_FailsBeforeFemapIsStarted()
        {
            var result = Exchange().WriteDeck(SolvableModel(out _), Path.Combine(_dir, "out.bdf"), analysisSetId: 99);

            Assert.False(result.Succeeded);
            Assert.Contains("no analysis set 99", result.Run.FailureMessage);
            Assert.Equal(0, _connections);
        }

        [Fact]
        public void WriteDeck_NonNastranAnalysisSet_IsRefused_BecauseFemapWouldPromptForOptions()
        {
            var model = SolvableModel(out var set);
            set.AnalysisProgram = FEMAP_AnalysisSet.AnalysisProgramEnum.ABAQUS;

            var result = Exchange().WriteDeck(model, Path.Combine(_dir, "out.bdf"), set.FEMAP_ID);

            Assert.False(result.Succeeded);
            Assert.Contains("Nastran", result.Run.FailureMessage);
            Assert.Equal(0, _connections);
        }

        [Fact]
        public void WriteDeck_ModelThatWouldNotSolve_ListsWhy_BeforeFemapIsStarted()
        {
            var model = SolvableModel(out var set);
            set.MyCases.Clear();

            var result = Exchange().WriteDeck(model, Path.Combine(_dir, "out.bdf"), set.FEMAP_ID);

            Assert.False(result.Succeeded);
            Assert.Contains("no analysis cases", result.Run.FailureMessage);
            Assert.Equal(0, _connections);
        }

        [Fact]
        public void WriteDeck_ValidModel_ReachesFemap()
        {
            var model = SolvableModel(out var set);

            var result = Exchange().WriteDeck(model, Path.Combine(_dir, "out.bdf"), set.FEMAP_ID);

            Assert.Equal(1, _connections);
            Assert.False(result.Succeeded);
        }

        //  Two-bar cantilever, fixed at node 1, tip load at node 3, Nastran linear static
        private static FEMAP_Model SolvableModel(out FEMAP_AnalysisSet set)
        {
            var model = new FEMAP_Model("Cantilever");
            var steel = model.AddMaterial(new FEMAP_Material(0, "Steel") { YoungsModulus = 2e11, PoissonsRatio = 0.3, Density = 7850 });
            var bar = FEMAP_Property.Beam(0, "Bar", steel, 1e-3, 1e-6, 1e-6, 2e-6);
            bar.Family = FEMAP_Element.ElementFamilyEnum.Bar;
            var n1 = model.AddNode(0, 0, 0);
            var n2 = model.AddNode(0.5, 0, 0);
            var n3 = model.AddNode(1, 0, 0);
            foreach (var (a, b) in new[] { (n1, n2), (n2, n3) })
                model.AddElement(FEMAP_Element.TopologyEnum.Line2, bar, a, b).Orientation = Mathematics.Vector.FromCartesian(0, 1, 0);

            var constraints = model.AddConstraintSet("Root");
            constraints.Add(FEMAP_Constraint.Fixed()).ApplyTo(n1);
            var loads = model.AddLoadSet("Tip");
            loads.Add(FEMAP_Load.Force(0, 0, -1000)).ApplyTo(n3);

            set = model.AddAnalysisSet("Static", FEMAP_AnalysisSet.AnalysisTypeEnum.LinearStatic,
                                       FEMAP_AnalysisSet.AnalysisProgramEnum.MSC_Nastran);
            set.AddCase(constraints, loads);
            return model;
        }
    }
}
