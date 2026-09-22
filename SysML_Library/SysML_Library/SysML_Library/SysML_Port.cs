using System;
using System.Collections.Generic;
using System.Linq;

namespace SysML
{
    public enum SysML_PortDirection
    {
        Inbound,
        Outbound,
        Bidirectional
    }

    public sealed class SysML_Port : SysML_NamedElement
    {
        public SysML_Port(string name, SysML_PortDirection direction, string? description = null)
            : base(name, description)
        {
            Direction = direction;
        }

        public SysML_PortDirection Direction { get; private set; }

        public IList<SysML_Port> Connections { get; } = new List<SysML_Port>();

        public void ChangeDirection(SysML_PortDirection direction)
        {
            Direction = direction;
            Touch();
        }

        public void Connect(SysML_Port other)
        {
            ArgumentNullException.ThrowIfNull(other);

            if (ReferenceEquals(this, other) || Connections.Contains(other))
            {
                return;
            }

            Connections.Add(other);
            if (!other.Connections.Contains(this))
            {
                other.Connections.Add(this);
            }

            Touch();
            other.Touch();
        }

        public void Disconnect(SysML_Port other)
        {
            if (other is null)
            {
                return;
            }

            if (Connections.Remove(other))
            {
                Touch();
            }

            other.Connections.Remove(this);
        }

        public override string ToString() => $"{Name} ({Direction})";
    }
}
