function pdqSimulateMission(waypoints,planFile,outDir,~)
p=jsondecode(fileread(planFile));
m=uavMission(PlanFile=waypoints,HomeLocation=[p.HomeLat p.HomeLon p.HomeElevationM],Speed=p.SpeedMps);
warningText='';
if p.Items(end).Command==20
    % R2025b's importer ignores MAV_CMD_NAV_RETURN_TO_LAUNCH. Expand it for
    % preview only, matching the home-relative RTL settings used by our SITL stage.
    previous=p.Items(end-1);height=max(p.CruiseAltM,previous.AltM);
    if height>previous.AltM,addWaypoint(m,[previous.Lat previous.Lon height]);end
    addWaypoint(m,[p.HomeLat p.HomeLon height]);
    addLand(m,[p.HomeLat p.HomeLon 0]);
    warningText='RTL preview expands return-home into climb if needed, home transit and landing; SITL validates actual completion separately.';
end
parser=multirotorMissionParser;
traj=parse(parser,m);
t=linspace(traj.StartTime,traj.EndTime,max(2,ceil((traj.EndTime-traj.StartTime)*10)+1))';
motion=query(traj,t); pos=motion(:,1:3);
assert(all(isfinite(pos),'all'),'Trajectory contains invalid positions.');
writetable(array2table([t,pos],VariableNames={'TimeSeconds','NorthM','EastM','DownM'}),fullfile(outDir,'trajectory.csv'));
s=struct('FlightTimeSeconds',traj.EndTime-traj.StartTime,'Kind','Reference trajectory, not flight dynamics','Warning',warningText);
fid=fopen(fullfile(outDir,'trajectory_summary.json'),'w'); cleaner=onCleanup(@()fclose(fid)); fprintf(fid,'%s',jsonencode(s)); clear cleaner
fig=figure(Visible='off'); finish=onCleanup(@()close(fig)); show(traj); axis equal
exportgraphics(fig,fullfile(outDir,'trajectory.png'));
end
