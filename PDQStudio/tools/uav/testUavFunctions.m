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
disp('UAV numeric regression passed');
end
