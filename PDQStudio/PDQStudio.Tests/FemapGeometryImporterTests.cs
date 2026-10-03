using System;
using System.Collections.Generic;
using System.IO;
using DWM.Shared.Tooling.Fea;
using Xunit;

namespace PDQStudio.Tests;

public sealed class FemapGeometryImporterTests
{
    [Theory]
    [InlineData(".step", "feFileReadStep")]
    [InlineData(".STP", "feFileReadStep")]
    [InlineData(".stl", "feFileReadStl")]
    public void ImportsIntoNewModelAndLeavesSessionOpen(string extension, string method)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + extension);
        File.WriteAllText(path, "fixture");
        try
        {
            var session = new FakeSession();
            new FemapGeometryImporter(() => session).Import(path);
            Assert.True(session.Detached);
            Assert.Equal("feFileNew", session.Calls[1].Method);
            Assert.Equal(method, session.Calls[2].Method);
            Assert.Equal(method == "feFileReadStep" ? new object[] { path } :
                new object[] { false, path, false, true, false, false, 0.000001 }, session.Calls[2].Args);
            Assert.Equal("feViewRegenerate", session.Calls[3].Method);
            Assert.Equal(new object[] { 0 }, session.Calls[3].Args);
            Assert.DoesNotContain(session.Calls, c => c.Method is "feFileClose" or "feFileSave");
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("feFileNew", 0)]
    [InlineData("feFileReadStl", 3)]
    [InlineData("feFileReadStl", null)]
    public void ReportsFailuresAndStops(string failedMethod, int? status)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".stl");
        File.WriteAllText(path, "fixture");
        try
        {
            var session = new FakeSession { FailedMethod = failedMethod, FailureStatus = status };
            Assert.Throws<FemapSessionException>(() => new FemapGeometryImporter(() => session).Import(path));
            Assert.Equal(failedMethod, session.Calls[^1].Method);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void InvalidFilesDoNotStartFemap()
    {
        var importer = new FemapGeometryImporter(() => throw new Exception("Must not start"));
        Assert.Throws<NotSupportedException>(() => importer.Import("geometry.txt"));
        Assert.Throws<FileNotFoundException>(() => importer.Import(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".stl")));
    }

    private sealed class FakeSession : IFemapSession
    {
        public List<(string Method, object[] Args)> Calls { get; } = new();
        public bool IsAttachedToExistingInstance => true;
        public bool Detached { get; private set; }
        public string? FailedMethod { get; init; }
        public int? FailureStatus { get; init; }
        public object? Invoke(string method, params object[] args)
        {
            Calls.Add((method, args));
            return method == FailedMethod ? FailureStatus : -1;
        }
        public void Detach() => Detached = true;
        public void Dispose() { }
    }
}
