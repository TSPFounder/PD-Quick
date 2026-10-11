function pdqCheckRoute(~,planFile,outDir,~)
% Geographic GeoTIFF DEM in metres in the same vertical datum as HomeElevationM.
p=jsondecode(fileread(planFile));
[dem,R]=readgeoraster(p.DemPath,OutputType="double");
assert(isa(R,'map.rasterref.GeographicCellsReference') || isa(R,'map.rasterref.GeographicPostingsReference'), ...
    'Select a geographic (latitude/longitude) DEM; projected rasters are not supported.');
info=georasterinfo(p.DemPath);
if ~isempty(info.MissingDataIndicator), dem(dem==info.MissingDataIndicator)=NaN; end
assert(ismatrix(dem),'DEM must have one elevation band.');
w=p.Items; w=w([w.Command]~=3000); lat=[p.HomeLat;[w.Lat]']; lon=[p.HomeLon;[w.Lon]'];
alt=[0;[w.AltM]']; total=0; clearance=[]; rows=[];
% Sample every leg at <= 5 m horizontal spacing. Include transit to landing,
% but exclude vertical takeoff/landing phases from the cruise clearance threshold.
for k=2:numel(lat)
    d=deg2rad(distance(lat(k-1),lon(k-1),lat(k),lon(k)))*6371008.8;
    n=max(2,ceil(d/5)+1); f=linspace(0,1,n)';
    a=lat(k-1)+(lat(k)-lat(k-1))*f; b=lon(k-1)+(lon(k)-lon(k-1))*f;
    z=alt(k-1)+(alt(k)-alt(k-1))*f;
    if ismember(w(k-1).Command,[21 85]), z(:)=alt(k-1); end % Approach at preceding cruise altitude, before vertical land.
    if w(k-1).Command==20, z(:)=max(p.CruiseAltM,alt(k-1)); end
    ground=geointerp(dem,R,a,b,'linear');
    assert(all(isfinite(ground)),'DEM does not cover the full route or contains missing elevation samples.');
    c=p.HomeElevationM+z-ground;
    if k>2 && d>0, clearance=[clearance;c]; end %#ok<AGROW>
    rows=[rows;[repmat(k-1,n,1),a,b,z,ground,c]]; total=total+d; %#ok<AGROW>
end
assert(~isempty(clearance),'Terrain checking requires a horizontal transit leg.');
writetable(array2table(rows,VariableNames={'Seq','Lat','Lon','AltRelativeM','TerrainElevationM','ClearanceM'}),fullfile(outDir,'route_clearance.csv'));
homeGround=geointerp(dem,R,p.HomeLat,p.HomeLon,'linear');
assert(isfinite(homeGround),'DEM does not cover home elevation.');
homeMismatch=abs(homeGround-p.HomeElevationM);
% Line of sight from home at home elevation to each waypoint, along the DEM profile.
los=false(numel(w),1);
for k=1:numel(w)
    los(k)=los2(dem,R,p.HomeLat,p.HomeLon,w(k).Lat,w(k).Lon,p.HomeElevationM+p.ObserverHeightM,p.HomeElevationM+w(k).AltM,'MSL','MSL');
end
s=struct('RouteLengthM',total,'MinClearanceM',min(clearance),'LineOfSight',los, ...
    'HomeTerrainElevationM',homeGround,'HomeElevationMismatchM',homeMismatch,'ObserverHeightM',p.ObserverHeightM,'TerrainSampleSpacingM',5,'VerticalDatum','DEM and home elevation must share a vertical datum', ...
    'Warning','Cruise check excludes vertical takeoff and landing; obstacles between DEM samples are not certified.');
fid=fopen(fullfile(outDir,'route_summary.json'),'w'); cleaner=onCleanup(@()fclose(fid)); fprintf(fid,'%s',jsonencode(s)); clear cleaner
fig=figure(Visible='off'); finish=onCleanup(@()close(fig)); geoplot(lat,lon,'-o'); geobasemap none
exportgraphics(fig,fullfile(outDir,'route_map.png'));
end
