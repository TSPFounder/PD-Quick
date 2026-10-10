function smokeUavMission(outDir)
% Opt-in MATLAB R2025b smoke test using a synthetic flat DEM, never a vehicle.
if nargin==0, outDir=tempname; end
if ~isfolder(outDir),mkdir(outDir);end
p=struct('MissionID','smoke','HomeLat',47.397742,'HomeLon',8.545594, ...
    'HomeElevationM',500,'CruiseAltM',30,'SpeedMps',5);
p.Items=struct('Seq',{1,2,3},'Command',{22,16,21}, ...
    'Lat',{47.397742,47.397942,47.397942},'Lon',{8.545594,8.545794,8.545794}, ...
    'AltM',{30,30,0},'AcceptanceRadiusM',{3,3,3});
p.DemPath=fullfile(outDir,'terrain.tif');
R=georefcells([47.39 47.41],[8.54 8.56],[400 400]);
geotiffwrite(p.DemPath,500*ones(400),R);
for returnHome=[false,true]
    directory=fullfile(outDir,"route-"+returnHome);mkdir(directory);
    if returnHome,p.Items(3).Command=20;p.Items(3).Lat=p.HomeLat;p.Items(3).Lon=p.HomeLon;end
    planFile=fullfile(directory,'plan.json');
    fid=fopen(planFile,'w');fprintf(fid,'%s',jsonencode(p));fclose(fid);
    waypoints=fullfile(directory,'mission.waypoints');
    fid=fopen(waypoints,'w');fprintf(fid,'QGC WPL 110\n0\t1\t0\t16\t0\t0\t0\t0\t47.3977420\t8.5455940\t500\t1\n');
    for k=1:3,w=p.Items(k);fprintf(fid,'%d\t0\t3\t%d\t0\t3\t0\t0\t%.7f\t%.7f\t%.3f\t1\n',k,w.Command,w.Lat,w.Lon,w.AltM);end
    fclose(fid);
    pdqSimulateMission(waypoints,planFile,directory,'');
    pdqCheckRoute('',planFile,directory,'');
end
testUavFunctions;
disp("UAV MATLAB smoke succeeded: "+outDir);
end
