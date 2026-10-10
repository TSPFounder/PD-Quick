function pdqCompareFlight(~,planFile,outDir,logFile)
% GPS altitude is AMSL. Home elevation and DEM must use the same datum.
p=jsondecode(fileread(planFile)); reader=ardupilotreader(logFile);
messages=readMessages(reader,MessageNames={'GPS'});
assert(~isempty(messages),'Flight log has no GPS evidence.');
g=messages.MsgData{1};
assert(all(ismember({'Lat','Lng','Alt','Status'},g.Properties.VariableNames)),'GPS message schema is unsupported.');
g=g(g.Status>=3,:); assert(height(g)>=2,'Flight log needs at least two valid GPS fixes.');
assert(istimetable(g),'GPS evidence must include timestamped samples.');
t=seconds(g.Properties.RowTimes-g.Properties.RowTimes(1));
lat=g.Lat; lon=g.Lng; alt=g.Alt-p.HomeElevationM;
assert(all(isfinite([lat;lon;alt;t])),'GPS evidence contains invalid values.');
[cross,altitudeError]=pdqRouteErrors(p,lat,lon,alt);
writetable(table(t,lat,lon,alt,cross,altitudeError,VariableNames={'TimeSeconds','Lat','Lon','AltRelativeM','CrossTrackErrorM','AltitudeErrorM'}),fullfile(outDir,'flight_comparison.csv'));
s=struct('MaxCrossTrackErrorM',max(cross),'MaxAltitudeErrorM',max(altitudeError),'FlightTimeSeconds',max(t)-min(t), ...
    'GPSValidSamples',height(g),'ComparisonMethod','Nearest 3-D route segment including vertical takeoff and landing; GPS duration includes ground time');
fid=fopen(fullfile(outDir,'flight_comparison_summary.json'),'w'); cleaner=onCleanup(@()fclose(fid)); fprintf(fid,'%s',jsonencode(s));
end
