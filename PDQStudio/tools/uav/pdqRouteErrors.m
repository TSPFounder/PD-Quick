function [cross,altitudeError] = pdqRouteErrors(p,lat,lon,alt)
% Compare samples with the nearest 3-D route segment, including vertical flight phases.
w=p.Items; w=w([w.Command]~=3000); a=p.HomeLat; b=p.HomeLon; z=0;
for k=1:numel(w)
    if w(k).Command==20
        % Copter RTL climbs to at least its configured cruise/RTL height, returns, then lands.
        zReturn=max(p.CruiseAltM,z(end));
        a(end+1,1)=a(end);b(end+1,1)=b(end);z(end+1,1)=zReturn;
    end
    if ismember(w(k).Command,[21 85]) || w(k).Command==20
        % Transit to the landing/home position at the preceding route altitude, then descend.
        a(end+1,1)=w(k).Lat; b(end+1,1)=w(k).Lon; z(end+1,1)=z(end);
    end
    a(end+1,1)=w(k).Lat; b(end+1,1)=w(k).Lon; z(end+1,1)=w(k).AltM;
end
assert(max(abs(a-p.HomeLat))<1 && max(abs(b-p.HomeLon))<1,'Comparison supports local UAV routes within one degree of home.');
scale=6371008.8*pi/180;
assert(abs(cosd(p.HomeLat))>1e-6,'Local comparison does not support a polar home position.');
route=[(b-p.HomeLon)*scale*cosd(p.HomeLat),(a-p.HomeLat)*scale,z];
samples=[(lon-p.HomeLon)*scale*cosd(p.HomeLat),(lat-p.HomeLat)*scale,alt];
cross=zeros(numel(lat),1); altitudeError=cross;
for i=1:numel(lat)
    best=Inf;
    for k=2:size(route,1)
        v=route(k,:)-route(k-1,:); d=dot(v,v);
        if d==0, f=0; else, f=min(1,max(0,dot(samples(i,:)-route(k-1,:),v)/d)); end
        e=samples(i,:)-(route(k-1,:)+f*v); distanceToLeg=norm(e);
        if distanceToLeg<best
            best=distanceToLeg; cross(i)=norm(e(1:2)); altitudeError(i)=abs(e(3));
        end
    end
end
end
