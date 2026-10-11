using System;
using System.Collections.Generic;
using Mathematics;

namespace AircraftObjects
{
    public sealed class FlightPath
    {
        private readonly List<Vector> _waypoints;

        public FlightPath()
        {
            _waypoints = new List<Vector>();
        }

        public IReadOnlyList<Vector> Waypoints => _waypoints;

        public DateTime CreatedOn { get; } = DateTime.UtcNow;

        public Vector? Departure => _waypoints.Count > 0 ? _waypoints[0] : null;

        public Vector? Destination => _waypoints.Count > 0 ? _waypoints[^1] : null;

        public void AddWaypoint(Vector waypoint)
        {
            _waypoints.Add(waypoint);
        }

        public void Clear() => _waypoints.Clear();
    }
}
