using System;
using System.Collections.Generic;
using Structure;

namespace Structure
{
    public class Cable
    {
        private readonly List<Wire> _wires;

        public Cable()
        {
            _wires = new List<Wire>();
        }

        public IReadOnlyCollection<Wire> Wires => _wires.AsReadOnly();

        public Wire? CurrentWire { get; private set; }

        public void AddWire(Wire wire)
        {
            ArgumentNullException.ThrowIfNull(wire);
            _wires.Add(wire);
            CurrentWire ??= wire;
        }

        public Boolean SelectWire(Predicate<Wire> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            CurrentWire = _wires.Find(predicate);
            return CurrentWire is not null;
        }
    }
}
