function pdqCompareFlight(~,planFile,outDir,logFile)
% Use the flight controller's canonical position and height relative to home.
p=jsondecode(fileread(planFile));reader=ardupilotreader(logFile);
s=struct('EvidenceStatus','Inconclusive','Reason','','AltitudeSource','POS.RelHomeAlt');
try
    messages=readMessages(reader,MessageNames={'POS'});assert(~isempty(messages),'PDQ:InsufficientEvidence','Log has no canonical POS evidence.');
    g=messages.MsgData{1};assert(istimetable(g) && all(ismember({'Lat','Lng','RelHomeAlt'},g.Properties.VariableNames)),'PDQ:InsufficientEvidence','Log has no timestamped relative-home position evidence.');
    g=g(isfinite(g.Lat)&isfinite(g.Lng)&isfinite(g.RelHomeAlt),:);assert(height(g)>=2,'PDQ:InsufficientEvidence','Log needs at least two valid relative-home position samples.');
    t=seconds(g.Properties.RowTimes-g.Properties.RowTimes(1));lat=g.Lat;lon=g.Lng;alt=g.RelHomeAlt;
    assert(all(diff(t)>0),'PDQ:InsufficientEvidence','Position log has unordered samples.');
    if isfield(p,'RequireParameterParity') && p.RequireParameterParity
        params=readMessages(reader,MessageNames={'PARM'});
        assert(~isempty(params),'PDQ:InsufficientEvidence','Flown log has no PARM evidence to compare with simulator settings.');
        values=params.MsgData{1};names=strip(string(values.Name),char(0));
        for k=1:numel(p.ExpectedParameters)
            expected=p.ExpectedParameters(k);idx=find(names==string(expected.Name));scale=1;
            if isempty(idx),idx=find(names==string(expected.LegacyName));scale=expected.LegacyScale;end
            assert(~isempty(idx),'PDQ:InsufficientEvidence','Missing logged parameter: %s',expected.Name);
            assert(all(abs(double(values.Value(idx))-expected.Value*scale)<=.01*scale),'PDQ:InsufficientEvidence','Real-flight parameter differs from simulated settings: %s',expected.Name);
        end
    end
    [cross,altitudeError]=pdqRouteErrors(p,lat,lon,alt);completion=pdqAssessFlight(p,t,lat,lon,alt);
    s=completion;s.EvidenceStatus='Evaluated';s.Reason='';s.AltitudeSource='POS.RelHomeAlt';
    s.MaxCrossTrackErrorM=max(cross);s.MaxAltitudeErrorM=max(altitudeError);s.FlightTimeSeconds=max(t)-min(t);
    s.PositionSamples=height(g);s.MaxSampleGapSeconds=max(diff(t));s.ComparisonMethod='Ordered endpoint completion plus nearest 3-D route distance using canonical height above home';
    s.Warning='Straight-segment comparison does not model fixed-wing turn radius or VTOL dynamics. Real-aircraft parameters must match the exported parameter manifest.';
    if s.MaxSampleGapSeconds>2,s.Warning=[s.Warning sprintf(' Position samples have a maximum gap of %.3f seconds; tracking-error maxima apply only to recorded samples. Every endpoint still requires an actual sample in order.',s.MaxSampleGapSeconds)];end
    writetable(table(t,lat,lon,alt,cross,altitudeError,VariableNames={'TimeSeconds','Lat','Lon','AltRelativeM','CrossTrackErrorM','AltitudeErrorM'}),fullfile(outDir,'flight_comparison.csv'));
catch ex
    s.EvidenceStatus='ExecutionError';
    if strcmp(ex.identifier,'PDQ:InsufficientEvidence'),s.EvidenceStatus='Inconclusive';end
    s.Reason=ex.message;
    writetable(table(string(ex.message),VariableNames={'InsufficientEvidence'}),fullfile(outDir,'flight_comparison.csv'));
end
fid=fopen(fullfile(outDir,'flight_comparison_summary.json'),'w');finish=onCleanup(@()fclose(fid));fprintf(fid,'%s',jsonencode(s));
end
