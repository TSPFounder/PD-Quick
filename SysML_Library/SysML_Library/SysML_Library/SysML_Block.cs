using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace SysML
{
    public class SysML_Block : SysML_NamedElement
    {
        public SysML_Block(SysML_BlockTypeEnum blockType, string name, string? description = null)
            : base(name, description)
        {
            BlockType = blockType;
        }

        public SysML_BlockTypeEnum BlockType { get; }

        public IList<SysML_Port> Ports { get; } = new List<SysML_Port>();

        public IList<SysML_Block> OwnedBlocks { get; } = new List<SysML_Block>();

        public IList<SysML_Block> Owners { get; } = new List<SysML_Block>();

        public IDictionary<string, object?> ExtendedProperties { get; } = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        public bool IsAbstract { get; private set; }

        public bool IsDeprecated { get; private set; }

        public SysML_Port AddPort(SysML_Port port)
        {
            ArgumentNullException.ThrowIfNull(port);

            Ports.Add(port);
            Touch();
            return port;
        }

        public SysML_Port CreatePort(string name, SysML_PortDirection direction, string? description = null)
        {
            var port = new SysML_Port(name, direction, description);
            return AddPort(port);
        }

        public SysML_Block AddOwnedBlock(SysML_Block block)
        {
            ArgumentNullException.ThrowIfNull(block);

            if (!OwnedBlocks.Contains(block))
            {
                OwnedBlocks.Add(block);
                block.Owners.Add(this);
                Touch();
            }

            return block;
        }

        public bool RemoveOwnedBlock(Guid blockId)
        {
            var target = OwnedBlocks.FirstOrDefault(block => block.Id == blockId);
            if (target is null)
            {
                return false;
            }

            OwnedBlocks.Remove(target);
            target.Owners.Remove(this);
            Touch();
            return true;
        }

        public IReadOnlyList<SysML_Block> GetOwnedBlocks(Func<SysML_Block, bool>? predicate = null)
        {
            var query = predicate is null ? OwnedBlocks : OwnedBlocks.Where(predicate);
            return new ReadOnlyCollection<SysML_Block>(query.ToList());
        }

        public IReadOnlyList<SysML_Port> GetPorts(Func<SysML_Port, bool>? predicate = null)
        {
            var query = predicate is null ? Ports : Ports.Where(predicate);
            return new ReadOnlyCollection<SysML_Port>(query.ToList());
        }

        public void MarkAbstract(bool value = true)
        {
            IsAbstract = value;
            Touch();
        }

        public void MarkDeprecated(bool value = true)
        {
            IsDeprecated = value;
            Touch();
        }

        public void SetExtendedProperty(string key, object? value)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Key must be provided", nameof(key));
            }

            ExtendedProperties[key.Trim()] = value;
            Touch();
        }

        public bool TryGetExtendedProperty<T>(string key, out T? value)
        {
            if (!ExtendedProperties.TryGetValue(key, out var raw) || raw is not T typed)
            {
                value = default;
                return false;
            }

            value = typed;
            return true;
        }

        public override string ToString() => $"{BlockType}: {Name}";

        public enum SysML_BlockTypeEnum
        {
            Package = 0,
            Action,
            Actor,
            Association,
            Hardware,
            Software,
            Datastore,
            Requirement,
            Constraint,
            Node,
            Profile,
            Stereotype,
            TestCase,
            View,
            ViewPoint,
            Comment
        }
    }
}
