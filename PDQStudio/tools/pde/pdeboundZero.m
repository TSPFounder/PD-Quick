function [q, g, h, r] = pdeboundZero(p, e, u, time)
%PDEBOUNDZERO Homogeneous Dirichlet boundary data for a scalar PDE.
% MATLAB R2011a PDE Toolbox boundary-file signature. For each edge,
% q and g are zero at the midpoint; h=1 and r=0 at both endpoints.
% This imposes u=0 on outer boundaries AND hole boundaries.
nEdges = size(e, 2);
q = zeros(1, nEdges);
g = zeros(1, nEdges);
h = ones(1, 2*nEdges);
r = zeros(1, 2*nEdges);
end
