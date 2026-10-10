using DWM.Shared.Tooling;
using DWM.Shared.Tooling.Uav;
using SE_Library;

namespace PDQStudio.Tests;
public sealed class SitlStageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sitl-fake-" + Guid.NewGuid().ToString("N"));
    public SitlStageTests() => Directory.CreateDirectory(_dir);
    [Theory]
    [InlineData("ok", true, "")]
    [InlineData("rejected", false, "upload")]
    [InlineData("missing-ack", false, "upload")]
    [InlineData("readback", false, "Readback")]
    [InlineData("stalled", false, "completion")]
    [InlineData("stale-log", false, "Fresh flight log")]
    public async Task SuccessNeedsReadbackEveryWaypointLandingDisarmAndFreshLog(string scenario, bool success, string failure)
    {
        var exe = Path.Combine(_dir, "fake.exe"); File.WriteAllText(exe, "fake"); var parm = Path.Combine(_dir, "copter.parm"); File.WriteAllText(parm, "test");
        var process = new FakeProcess(); var plan = UavMissionTests.Plan(); var session = new FakeSession(plan, _dir, scenario);
        var service = new SitlStageService(new FakeRunner(process), (_, _) => Task.FromResult<IMavLinkSession>(session));
        var result = await service.RunAsync(new(plan, exe, parm, _dir) { StepTimeout = TimeSpan.FromMilliseconds(50), FlightTimeout = TimeSpan.FromMilliseconds(50) });
        Assert.True(success == result.ProducedUsableOutput, result.FailureMessage); Assert.True(process.Stopped); Assert.True(session.Disposed);
        if (!success) Assert.Contains(failure, result.FailureMessage);
        else { Assert.Single(result.Outputs); Assert.Equal(ToolRunStatus.SucceededWithWarnings, result.Status); }
    }
    [Fact] public async Task CancellationStillStopsOwnedProcess()
    {
        var exe=Path.Combine(_dir,"fake.exe");File.WriteAllText(exe,"test"); var parm=Path.Combine(_dir,"test.parm");File.WriteAllText(parm,"test");
        var process = new FakeProcess(); using var source=new CancellationTokenSource();
        var service=new SitlStageService(new FakeRunner(process),(_,_)=> { source.Cancel(); return Task.FromResult<IMavLinkSession>(new FakeSession(UavMissionTests.Plan(),_dir,"ok")); });
        var result=await service.RunAsync(new(UavMissionTests.Plan(),exe,parm,_dir),source.Token);
        Assert.Equal(ToolRunStatus.Failed,result.Status);Assert.True(process.Stopped);
    }
    private sealed class FakeProcess : ISitlProcess { public bool Stopped; public bool IsRunning => !Stopped; public void Stop() => Stopped=true; public void Dispose()=>Stop(); }
    private sealed class FakeRunner(FakeProcess process) : ISitlProcessRunner { public ISitlProcess Start(string exe,IReadOnlyList<string> args,string directory) { Assert.Contains("tcp:5760",args); return process; } }
    private sealed class FakeSession : IMavLinkSession
    {
        private readonly FlightPlan _plan; private readonly string _dir; private readonly string _scenario;
        private readonly Queue<MavMessage> _messages = new(); private int _count;
        public bool Disposed;
        public FakeSession(FlightPlan plan, string dir, string scenario) { _plan=plan;_dir=dir;_scenario=scenario; Add(0,("autopilot",3)); }
        private void Add(uint id, params (string field, object value)[] fields) => _messages.Enqueue(new(id,1,1,fields.ToDictionary(f=>f.field,f=>f.value)));
        public Task SendAsync(uint id,IReadOnlyDictionary<string,object> fields,CancellationToken ct)
        {
            int N(string field)=>Convert.ToInt32(fields[field]);
            if(id is 76 or 75)
            {
                int command=N("command"); Add(77,("command",command),("result",0));
                if(command==511 && Convert.ToInt32(fields["param1"])==245) { Add(24,("fix_type",3)); Add(193,("flags",49)); }
                if(command==400) Add(0,("base_mode",128));
                if(command==22) Add(245,("landed_state",2));
                if(command==176 && Convert.ToInt32(fields["param2"])==3)
                {
                    for(var seq=1;seq<=_plan.Items.Count;seq++) if(_scenario!="stalled" || seq==1) Add(46,("seq",seq));
                    Add(245,("landed_state",1));Add(0,("base_mode",0));
                    Directory.CreateDirectory(Path.Combine(_dir,"logs"));var log=Path.Combine(_dir,"logs","flight.bin");File.WriteAllText(log,"flight data");if(_scenario=="stale-log")File.SetLastWriteTimeUtc(log,DateTime.UtcNow.AddHours(-1));
                }
            }
            if(id==44) { _count=N("count"); if(_scenario=="rejected")Add(47,("type",1)); else Add(51,("seq",0)); }
            if(id==73) { var seq=N("seq"); if(seq<_count-1)Add(40,("seq",seq+1)); else if(_scenario!="missing-ack")Add(47,("type",0)); }
            if(id==43) Add(44,("count",_count));
            if(id==23) Add(22,("param_id",fields["param_id"]),("param_value",fields["param_value"]));
            if(id==21) Add(22,("param_id",fields["param_id"]),("param_value",3));
            if(id==51)
            {
                int seq=N("seq"); var item=seq==0?new FlightPlanItem{Lat=_plan.HomeLat,Lon=_plan.HomeLon,AltM=_plan.HomeElevationM,Command=16}:_plan.Items[seq-1];
                Add(73,("seq",seq),("command",item.Command),("frame",seq==0?0:3),("x",(int)Math.Round(item.Lat*1e7)),("y",(int)Math.Round(item.Lon*1e7)),("z",_scenario=="readback" && seq==2 ? 100 : item.AltM),("param2",item.AcceptanceRadiusM));
            }
            return Task.CompletedTask;
        }
        public Task<MavMessage> ReceiveAsync(TimeSpan timeout,CancellationToken ct) { ct.ThrowIfCancellationRequested(); if(_messages.Count==0)throw new TimeoutException("No message");return Task.FromResult(_messages.Dequeue()); }
        public ValueTask DisposeAsync(){Disposed=true;return ValueTask.CompletedTask;}
    }
    public void Dispose()=>Directory.Delete(_dir,true);
}
