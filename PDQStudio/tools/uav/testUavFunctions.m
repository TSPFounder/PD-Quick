function testUavFunctions
% Numerical regression: ground/takeoff/landing samples must not be compared to cruise altitude.
p=struct('HomeLat',47,'HomeLon',8,'CruiseAltM',40);
p.Items=struct('Command',{22,16,21},'Lat',{47,47.001,47.001},'Lon',{8,8.001,8.001},'AltM',{30,30,0});
[c,a]=pdqRouteErrors(p,[47;47;47.0005;47.001;47.001],[8;8;8.0005;8.001;8.001],[0;15;30;15;0]);
assert(max(c)<1e-6 && max(a)<1e-6,'Valid vertical/route samples must have zero error');
[c,a]=pdqRouteErrors(p,47.0005,8.002,45);
assert(c>5 && a>5,'Off-route/altitude samples must be detected');
p.Items(3).Command=20;p.Items(3).Lat=p.HomeLat;p.Items(3).Lon=p.HomeLon;
[c,a]=pdqRouteErrors(p,[47.001;47.0005;47;47],[8.001;8.0005;8;8],[35;40;20;0]);
assert(max(c)<1e-6 && max(a)<1e-6,'RTL climb, transit and landing must match the reference');
p.Items=struct('Command',{84,3000,16,85},'Lat',{47,0,47.001,47.001},'Lon',{8,0,8.001,8.001},'AltM',{30,0,30,0});
[c,a]=pdqRouteErrors(p,[47;47.0005;47.001],[8;8.0005;8.001],[15;30;15]);
assert(max(c)<1e-6 && max(a)<1e-6,'VTOL endpoints and non-geographic transition items must match route geometry');
p.MaxAltitudeErrorM=5;
p.Items=struct('Seq',{1,2,3},'Command',{22,16,21},'Lat',{47,47.001,47.001},'Lon',{8,8.001,8.001},'AltM',{30,30,0},'AcceptanceRadiusM',{3,3,3});
s=pdqAssessFlight(p,(0:4)',[47;47;47.0005;47.001;47.001],[8;8;8.0005;8.001;8.001],[0;30;30;30;0]);
assert(s.RouteCompleted && isempty(s.MissingSeq),'Valid ordered route should complete');
s=pdqAssessFlight(p,(0:4)',47*ones(5,1),8*ones(5,1),zeros(5,1));
assert(~s.RouteCompleted && ~s.AirborneObserved && numel(s.MissingSeq)==3,'Parked aircraft must never pass');
s=pdqAssessFlight(p,(0:4)',[47;47.001;47;47.001;47.001],[8;8.001;8;8.001;8.001],[0;30;30;0;0]);
assert(~s.RouteCompleted && ismember(2,s.MissingSeq),'Out-of-order waypoint must not count');
s=pdqAssessFlight(p,(0:5)',[47;47;47.001;47.001;47.001;47.001],[8;8;8.001;8.001;8.001;8.001],[0;30;30;4;3;0]);
assert(s.RouteCompleted && s.LandingObserved,'Must continue sampling until landing height is observed');
s=pdqAssessFlight(p,(0:4)',[47;47;47.001;47.001;47.001],[8;8;8.001;8.001;8.001],[0;30;50;15;0]);
assert(~s.RouteCompleted,'Waypoint at the wrong height must not pass');
p.Items(1).Command=84;p.Items(3).Command=85;
s=pdqAssessFlight(p,(0:4)',[47;47;47.0005;47.001;47.001],[8;8;8.0005;8.001;8.001],[0;30;30;30;0]);
assert(s.RouteCompleted,'VTOL endpoints must complete in order');
disp('UAV numeric regression passed: geometry, parked, ordered endpoints, height and landing');
end
