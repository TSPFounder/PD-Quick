function s=pdqAssessFlight(p,t,lat,lon,alt)
% Ordered endpoint evidence; one sample cannot satisfy multiple route items.
w=p.Items;w=w(~ismember([w.Command],[178 3000]));
s=struct('RouteCompleted',false,'ReachedSeq',[],'MissingSeq',[w.Seq],'AirborneObserved',false,'LandingObserved',false);
assert(numel(t)>=2 && all(diff(t)>0),'Position evidence must have increasing timestamps.');
scale=6371008.8*pi/180;next=1;reached=[];
for k=1:numel(t)
    target=w(next);radius=max(.05,target.AcceptanceRadiusM);
    if ismember(target.Command,[22 84 20 21 85]),radius=3;end
    horizontal=hypot((lat(k)-target.Lat)*scale,(lon(k)-target.Lon)*scale*cosd(p.HomeLat));
    s.AirborneObserved=s.AirborneObserved || alt(k)>min(2,w(1).AltM/2);
    if horizontal<=radius && abs(alt(k)-target.AltM)<=p.MaxAltitudeErrorM && (next<numel(w) || alt(k)<=min(2,p.MaxAltitudeErrorM))
        % Never accept the takeoff endpoint while parked, even with a loose altitude tolerance.
        if next==1 && ~s.AirborneObserved,continue;end
        reached(end+1)=target.Seq;next=next+1; %#ok<AGROW>
        if next>numel(w),break;end
    end
end
s.ReachedSeq=reached;s.MissingSeq=setdiff([w.Seq],reached,'stable');
s.LandingObserved=next>numel(w) && s.AirborneObserved && alt(k)<=min(2,p.MaxAltitudeErrorM);
s.RouteCompleted=isempty(s.MissingSeq) && s.AirborneObserved && s.LandingObserved;
end
