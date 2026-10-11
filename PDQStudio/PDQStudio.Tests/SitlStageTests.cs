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
    [InlineData("coalesced", true, "")]
    [InlineData("coalesced-parked", false, "completion")]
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
        else { Assert.Equal(Path.Combine(_dir,"flight.bin"),Assert.Single(result.Outputs)); Assert.Equal("flight data",File.ReadAllText(result.Outputs[0])); Assert.Equal(ToolRunStatus.SucceededWithWarnings, result.Status); }
    }
    [Fact] public async Task CancellationStillStopsOwnedProcess()
    {
        var exe=Path.Combine(_dir,"fake.exe");File.WriteAllText(exe,"test"); var parm=Path.Combine(_dir,"test.parm");File.WriteAllText(parm,"test");
        var process = new FakeProcess(); using var source=new CancellationTokenSource();
        var service=new SitlStageService(new FakeRunner(process),(_,_)=> { source.Cancel(); return Task.FromResult<IMavLinkSession>(new FakeSession(UavMissionTests.Plan(),_dir,"ok")); });
        var result=await service.RunAsync(new(UavMissionTests.Plan(),exe,parm,_dir),source.Token);
        Assert.Equal(ToolRunStatus.Failed,result.Status);Assert.True(process.Stopped);
    }
    [Theory]
    [InlineData(FlightVehicleProfile.ArduPlaneQuadPlane, "quadplane")]
    [InlineData(FlightVehicleProfile.ArduPlaneTailsitter, "quadplane-copter_tailsitter")]
    public async Task QuadPlaneUsesArduPlaneModesVtolMissionAndTransitionEvidence(FlightVehicleProfile profile, string model)
    {
        var plan = UavMissionTests.QuadPlan(profile); var exe=Path.Combine(_dir,"plane.exe"); var parm=Path.Combine(_dir,"plane.parm"); File.WriteAllText(exe,"test"); File.WriteAllText(parm,"test");
        var process=new FakeProcess(); var runner=new FakeRunner(process); var session=new FakeSession(plan,_dir,"ok");
        var result=await new SitlStageService(runner,(_,_)=>Task.FromResult<IMavLinkSession>(session)).RunAsync(new(plan,exe,parm,_dir));
        Assert.True(result.ProducedUsableOutput,result.FailureMessage); Assert.Contains(model,runner.Arguments); Assert.True(process.Stopped);
        var commands=session.Sent.Where(m=>m.Id==76).ToArray();
        Assert.DoesNotContain(commands,m=>Convert.ToInt32(m.Fields["command"])==22);
        Assert.Contains(commands,m=>Convert.ToInt32(m.Fields["command"])==176 && Convert.ToInt32(m.Fields["param2"])==19);
        Assert.Contains(commands,m=>Convert.ToInt32(m.Fields["command"])==176 && Convert.ToInt32(m.Fields["param2"])==10);
        Assert.Contains(session.Sent,m=>m.Id==73 && Convert.ToInt32(m.Fields["command"])==3000 && Convert.ToInt32(m.Fields["param1"])==4);
        Assert.Contains("VtolStates",File.ReadAllText(Path.Combine(_dir,"mission-completion.json")));
    }
    [Fact]
    public async Task TailsitterRejectsParametersForDifferentMotorModel()
    {
        var plan=UavMissionTests.QuadPlan(FlightVehicleProfile.ArduPlaneTailsitter);
        var exe=Path.Combine(_dir,"plane.exe");var parm=Path.Combine(_dir,"tailsitter.parm");File.WriteAllText(exe,"test");File.WriteAllText(parm,"test");
        var process=new FakeProcess();var session=new FakeSession(plan,_dir,"bad-tail");
        var result=await new SitlStageService(new FakeRunner(process),(_,_)=>Task.FromResult<IMavLinkSession>(session)).RunAsync(new(plan,exe,parm,_dir));
        Assert.False(result.ProducedUsableOutput);Assert.Contains("Q_TAILSIT_ENABLE=2",result.FailureMessage);Assert.True(process.Stopped);
        Assert.DoesNotContain(session.Sent,m=>m.Id==76 && Convert.ToInt32(m.Fields["command"])==400);
    }
    [Theory]
    [InlineData("wrong-vehicle", "heartbeat")]
    [InlineData("bad-parameters", "Q_ENABLE")]
    [InlineData("no-fixed-wing", "transition telemetry")]
    [InlineData("transition-readback", "Readback")]
    public async Task QuadPlaneRejectsWrongVehicleParametersOrMissingTransitionEvidence(string scenario,string failure)
    {
        var plan=UavMissionTests.QuadPlan(); var exe=Path.Combine(_dir,"plane.exe"); var parm=Path.Combine(_dir,"plane.parm"); File.WriteAllText(exe,"test");File.WriteAllText(parm,"test");
        var process=new FakeProcess(); var session=new FakeSession(plan,_dir,scenario);
        var result=await new SitlStageService(new FakeRunner(process),(_,_)=>Task.FromResult<IMavLinkSession>(session)).RunAsync(new(plan,exe,parm,_dir));
        Assert.False(result.ProducedUsableOutput);Assert.Contains(failure,result.FailureMessage);Assert.True(process.Stopped);
    }
    private sealed class FakeProcess : ISitlProcess { public bool Stopped; public bool IsRunning => !Stopped; public void Stop() => Stopped=true; public void Dispose()=>Stop(); }
    private sealed class FakeRunner(FakeProcess process) : ISitlProcessRunner { public IReadOnlyList<string> Arguments = []; public ISitlProcess Start(string exe,IReadOnlyList<string> args,string directory) { Arguments=args; Assert.Contains("tcp:5760",args); return process; } }
    private sealed class FakeSession : IMavLinkSession
    {
        private readonly FlightPlan _plan; private readonly string _dir; private readonly string _scenario;
        private readonly Queue<MavMessage> _messages = new(); private int _count;
        public bool Disposed; public List<(uint Id, IReadOnlyDictionary<string, object> Fields)> Sent = new();
        public FakeSession(FlightPlan plan, string dir, string scenario) { _plan=plan;_dir=dir;_scenario=scenario; Add(0,("autopilot",3),("type",scenario=="wrong-vehicle"?2:plan.IsQuadPlane?1:2)); }
        private void Add(uint id, params (string field, object value)[] fields) => _messages.Enqueue(new(id,1,1,fields.ToDictionary(f=>f.field,f=>f.value)));
        public Task SendAsync(uint id,IReadOnlyDictionary<string,object> fields,CancellationToken ct)
        {
            Sent.Add((id,new Dictionary<string,object>(fields)));
            int N(string field)=>Convert.ToInt32(fields[field]);
            if(id is 76 or 75)
            {
                int command=N("command"); Add(77,("command",command),("result",0));
                if(command==511 && Convert.ToInt32(fields["param1"])==245) { Add(24,("fix_type",3)); Add(193,("flags",49)); }
                if(command==176 && Convert.ToInt32(fields["param2"])==19) Add(1,("onboard_control_sensors_health",1<<28));
                if(command==400) Add(0,("base_mode",128));
                if(command==22) Add(245,("landed_state",2));
                if(command==176 && Convert.ToInt32(fields["param2"])==(_plan.IsQuadPlane?10:3))
                {
                    if(_plan.IsQuadPlane) { Add(245,("landed_state",2),("vtol_state",3)); if(_scenario!="no-fixed-wing") Add(245,("landed_state",2),("vtol_state",4)); }
                    if(_scenario.StartsWith("coalesced"))Add(33,("lat",(int)Math.Round(_plan.HomeLat*1e7)),("lon",(int)Math.Round(_plan.HomeLon*1e7)),("relative_alt",_scenario=="coalesced-parked"?0:_plan.Items[0].AltM*1000));
                    var mission=WaypointsFile.MissionItems(_plan);
                    for(var seq=1;seq<=mission.Count;seq++) if(!(_scenario.StartsWith("coalesced") && seq==1) && mission[seq-1].Command is not (178 or 3000) && (_scenario!="stalled" || seq==1)) Add(46,("seq",seq));
                    Add(245,("landed_state",1),("vtol_state",_plan.IsQuadPlane?3:0));Add(0,("base_mode",0));
                    Directory.CreateDirectory(Path.Combine(_dir,"logs"));var log=Path.Combine(_dir,"logs","flight.bin");File.WriteAllText(log,"flight data");if(_scenario=="stale-log")File.SetLastWriteTimeUtc(log,DateTime.UtcNow.AddHours(-1));
                }
            }
            if(id==44) { _count=N("count"); if(_scenario=="rejected")Add(47,("type",1)); else Add(51,("seq",0)); }
            if(id==73) { var seq=N("seq"); if(seq<_count-1)Add(40,("seq",seq+1)); else if(_scenario!="missing-ack")Add(47,("type",0)); }
            if(id==43) Add(44,("count",_count));
            if(id==23) Add(22,("param_id",fields["param_id"]),("param_value",fields["param_value"]));
            if(id==21)
            {
                var name=new string((char[])fields["param_id"]).TrimEnd('\0');
                double value=name=="AIRSPEED_MIN"?1:name=="AIRSPEED_MAX"?35:name=="Q_ENABLE"?(_scenario=="bad-parameters"?0:1):name=="Q_TAILSIT_ENABLE"?(_scenario=="bad-tail"?1:_plan.VehicleProfile==FlightVehicleProfile.ArduPlaneTailsitter?2:0):3;
                Add(22,("param_id",fields["param_id"]),("param_value",value));
            }
            if(id==51)
            {
                int seq=N("seq"); var item=seq==0?new FlightPlanItem{Lat=_plan.HomeLat,Lon=_plan.HomeLon,AltM=_plan.HomeElevationM,Command=16}:WaypointsFile.MissionItems(_plan)[seq-1];
                Add(73,("seq",seq),("command",item.Command),("frame",seq==0?0:3),("x",(int)Math.Round(item.Lat*1e7)),("y",(int)Math.Round(item.Lon*1e7)),("z",_scenario=="readback" && seq==3 ? 100 : item.AltM),("param3",item.Command==178?-1:0),("param2",item.Command==178?_plan.SpeedMps:item.AcceptanceRadiusM),("param1",_scenario=="transition-readback" && item.Command==3000 ? 0 : item.Command==178?(_plan.IsQuadPlane?0:1):item.TransitionState));
            }
            return Task.CompletedTask;
        }
        public Task<MavMessage> ReceiveAsync(TimeSpan timeout,CancellationToken ct) { ct.ThrowIfCancellationRequested(); if(_messages.Count==0)throw new TimeoutException("No message");return Task.FromResult(_messages.Dequeue()); }
        public ValueTask DisposeAsync(){Disposed=true;return ValueTask.CompletedTask;}
    }
    public void Dispose()=>Directory.Delete(_dir,true);
}
