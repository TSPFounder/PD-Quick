using System;
using System.Collections.Generic;
using System.IO;
using DWM.Shared.Tooling.Fea;
using Xunit;

namespace PDQStudio.Tests
{
    public sealed class FemapModelEditorTests : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"femap_edit_{Guid.NewGuid():N}.dat");

        public void Dispose()
        {
            try { File.Delete(_path); } catch (IOException) { }
        }

        [Fact]
        public void Open_UsesFemapsFileOpenWorkflowAndLeavesFemapRunning()
        {
            File.WriteAllText(_path, "BEGIN BULK\nENDDATA\n");
            var session = new FakeSession();

            var resolved = new FemapModelEditor(() => session).Open(_path);

            Assert.True(session.Detached);
            var open = Assert.Single(session.Calls, call => call.Method == "feFileOpen");
            Assert.Equal(false, open.Args[0]);
            Assert.Equal(Path.GetFullPath(_path), open.Args[1]);
            Assert.Contains("feFileOpen", resolved);
        }

        [Fact]
        public void Open_RejectsFemapFailureCode()
        {
            File.WriteAllText(_path, "BEGIN BULK\nENDDATA\n");
            var session = new FakeSession { ReturnValue = 0 };

            var error = Assert.Throws<FemapSessionException>(() =>
                new FemapModelEditor(() => session).Open(_path));

            Assert.Contains("returned 0, not -1", error.Message);
        }

        [Fact]
        public void Open_ChecksFileBeforeStartingFemap()
        {
            var started = false;
            Assert.Throws<FileNotFoundException>(() =>
                new FemapModelEditor(() => { started = true; return new FakeSession(); }).Open(_path));
            Assert.False(started);
        }

        private sealed class FakeSession : IFemapSession
        {
            public List<(string Method, object[] Args)> Calls { get; } = new();
            public bool IsAttachedToExistingInstance => true;
            public bool Detached { get; private set; }
            public int ReturnValue { get; set; } = FemapApiNames.Success;
            public object? Invoke(string method, params object[] args)
            {
                Calls.Add((method, args));
                return ReturnValue;
            }
            public void Detach() => Detached = true;
            public void Dispose() { }
        }
    }
}
